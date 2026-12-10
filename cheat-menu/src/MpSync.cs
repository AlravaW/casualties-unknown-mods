using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesCheatMenu
{
    /// <summary>
    /// 联机方块同步（只在房主侧生效）。
    ///
    /// 背景：地形编辑器用 `WorldGeneration.SetBlock` 改方块。客机能不能看到，原本全靠 Together 的链路：
    /// `WorldGeneration_SetBlock_MultiplayerPatch.Prefix` 入队 → `WorldChunkSync.LateUpdate` 里 `FlushChangedBlocks()` 发包
    /// （消息 `NetmsgId.SetBlock` = 55，内容是一串 `ChangedBlockInfo{Vector2Int16 pos, ushort block}`，Unreliable）。
    /// 实测客机经常看不到地形编辑器放的方块，所以这里**自己按同样的报文格式直接发**，不再依赖它的入队/发送时机：
    ///   · 每 0.2 秒把攒下的方块改动打进一个 writer，`Net.Server_SendToClients(Unreliable, writer, AllClientIdsExceptHost)`
    ///   · 全部反射，不改别人 DLL；客机不需要装本插件
    ///   · 万一反射失败（联机 mod 版本不对），自动退回 Together 自己的队列 + FlushChangedBlocks
    /// </summary>
    internal static class MpSync
    {
        private const float FlushInterval = 0.2f;
        private const float LogInterval = 3f;
        private const int MaxQueued = 1024;

        private struct BlockChange
        {
            public int X;
            public int Y;
            public ushort Block;
        }

        private struct FluidChange
        {
            public int X;
            public int Y;
        }

        private static readonly List<BlockChange> Changes = new List<BlockChange>();
        private static readonly List<FluidChange> FluidChanges = new List<FluidChange>();
        private static readonly Dictionary<int, byte> PendingFluidChunks = new Dictionary<int, byte>();

        private static bool _probed;
        private static bool _directReady;
        private static bool _fluidReady;

        // 液体同步（复用 Together 自己的打包函数：32×32 chunk + deflate）
        private static MethodInfo _packFluidChunk;   // WorldChunkSync._Server_PackFluidChunk(Vector2UInt8)
        private static Type _fluidCoordType;         // Vector2UInt8
        private static ConstructorInfo _fluidCoordCtor;
        private static int _fluidSentTotal;
        private static bool _fluidSelfTested;

        // 直发所需
        private static MethodInfo _createWriter;     // Net.CreateWriter(byte)
        private static MethodInfo _sendToClients;    // Net.Server_SendToClients(DeliveryMethod, NetDataWriter, IEnumerable<knetid>)
        private static object _unreliable;           // boxed DeliveryMethod.Unreliable
        private static byte _setBlockMsgId;          // NetmsgId.SetBlock（55）
        private static Type _infoType;               // ChangedBlockInfo
        private static Type _v16Type;                // Vector2Int16
        private static ConstructorInfo _infoCtor;    // ChangedBlockInfo(in Vector2Int16, in ushort)
        private static ConstructorInfo _v16Ctor;     // Vector2Int16(short, short)
        private static MethodInfo _putGeneric;       // MyLiteNetLibExtensions.Put<T>(writer, value)
        private static PropertyInfo _clientsProp;    // ServerMain.AllClientIdsExceptHost

        // 回退：Together 自己的队列
        private static Type _patchType;
        private static MethodInfo _queue;            // Prefix(WorldGeneration, Vector2Int, ushort)
        private static MethodInfo _flush;            // FlushChangedBlocks()
        private static FieldInfo _changedBlocks;     // List<ChangedBlockInfo>
        private static bool _togetherPatched;
        private static int _queuedTotal;

        private static int _sentTotal;
        private static float _nextFlush;
        private static float _nextLog;

        /// <summary>方块的改动已经写进本地世界，这里补一手给客机的广播。</summary>
        internal static void BlockChanged(Vector2Int pos, ushort block)
        {
            if (!Mp.InMp || !Mp.IsHost)
            {
                return;
            }

            EnsureProbed();

            if (_directReady)
            {
                if (Changes.Count < MaxQueued)
                {
                    Changes.Add(new BlockChange { X = pos.x, Y = pos.y, Block = block });
                }

                return;
            }

            // 退回 Together 的队列
            if (_queue == null || _flush == null)
            {
                return;
            }

            WorldGeneration world = GameApi.World;
            if (world == null)
            {
                return;
            }

            try
            {
                _queue.Invoke(null, new object[] { world, pos, block });
                _queuedTotal++;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("联机方块同步入队失败：" + e.Message);
                _queue = null;
            }
        }

        /// <summary>液体改动：记下格子，Tick 时按 32×32 流体 chunk 打包发给客机。</summary>
        internal static void FluidChanged(int blockX, int blockY)
        {
            if (!Mp.InMp || !Mp.IsHost)
            {
                return;
            }

            EnsureProbed();
            if (!_fluidReady)
            {
                return;
            }

            if (FluidChanges.Count < MaxQueued)
            {
                FluidChanges.Add(new FluidChange { X = blockX, Y = blockY });
            }
        }

        /// <summary>每帧调用：攒一小批再发，别一格一个包。</summary>
        internal static void Tick()
        {
            if (!_fluidSelfTested && _fluidReady && GameApi.InRun())
            {
                _fluidSelfTested = true;
                SelfTestFluid();
            }

            if (Changes.Count == 0 && _queuedTotal == 0 && FluidChanges.Count == 0)
            {
                return;
            }

            float now = Time.unscaledTime;
            if (now < _nextFlush)
            {
                return;
            }

            _nextFlush = now + FlushInterval;

            if (Changes.Count > 0 && _directReady)
            {
                SendDirect();
            }

            if (FluidChanges.Count > 0 && _fluidReady)
            {
                SendFluid();
            }

            if (_queuedTotal > 0 && _flush != null)
            {
                try
                {
                    _flush.Invoke(null, null);
                    _queuedTotal = 0;
                }
                catch (Exception e)
                {
                    Plugin.Log.LogWarning("联机方块同步发送失败：" + e.Message);
                    _flush = null;
                }
            }
        }

        /// <summary>
        /// 液体：把改过的格子归到 32×32 的流体 chunk，直接调 Together 自己的 `_Server_PackFluidChunk`
        /// 打包（内容是 32×32 字节 deflate 后的整块），再发给所有客机 —— 客机的
        /// `ClientReceiver_WorldFluidTilemapChunk`（消息 191）会整块覆盖本地 fluid 数组。
        /// </summary>
        private static void SendFluid()
        {
            PendingFluidChunks.Clear();

            int cells = FluidChanges.Count;
            for (int i = 0; i < cells; i++)
            {
                FluidChange cell = FluidChanges[i];
                if (cell.X < 0 || cell.Y < 0)
                {
                    continue;
                }

                int cx = cell.X / 32;
                int cy = cell.Y / 32;
                if (cx > 31 || cy > 31)
                {
                    continue;
                }

                PendingFluidChunks[cy * 32 + cx] = 1;
            }

            FluidChanges.Clear();

            if (PendingFluidChunks.Count == 0)
            {
                return;
            }

            try
            {
                object clients = _clientsProp.GetValue(null);
                if (clients == null)
                {
                    return;
                }

                foreach (KeyValuePair<int, byte> pair in PendingFluidChunks)
                {
                    object coord = _fluidCoordCtor.Invoke(new object[]
                    {
                        (byte)(pair.Key % 32), (byte)(pair.Key / 32)
                    });

                    object writer = _packFluidChunk.Invoke(null, new object[] { coord });
                    if (writer == null)
                    {
                        continue;
                    }

                    _sendToClients.Invoke(null, new object[] { _unreliable, writer, clients });
                    _fluidSentTotal++;
                }

                float now = Time.unscaledTime;
                if (now >= _nextLog)
                {
                    _nextLog = now + LogInterval;
                    Plugin.Log.LogInfo("联机液体同步：已发送 " + _fluidSentTotal + " 个 32×32 流体块");
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("联机液体同步失败：" + e.Message);
            }
        }

        /// <summary>把攒下的改动按 Together 的报文格式直接发给所有客机。</summary>
        private static void SendDirect()
        {
            BlockChange[] batch = Changes.ToArray();
            Changes.Clear();
            if (batch.Length == 0)
            {
                return;
            }

            try
            {
                object writer = _createWriter.Invoke(null, new object[] { _setBlockMsgId });
                MethodInfo put = _putGeneric.MakeGenericMethod(_infoType);

                for (int i = 0; i < batch.Length; i++)
                {
                    object v16 = _v16Ctor.Invoke(new object[] { (short)batch[i].X, (short)batch[i].Y });
                    object info = _infoCtor.Invoke(new object[] { v16, batch[i].Block });
                    put.Invoke(null, new object[] { writer, info });
                }

                object clients = _clientsProp.GetValue(null);
                if (clients == null)
                {
                    return;
                }

                _sendToClients.Invoke(null, new object[] { _unreliable, writer, clients });

                _sentTotal += batch.Length;

                float now = Time.unscaledTime;
                if (now >= _nextLog)
                {
                    _nextLog = now + LogInterval;
                    Plugin.Log.LogInfo("联机方块同步：已直发 " + _sentTotal + " 格方块改动");
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("联机方块同步直发失败（下一批重试）：" + e.Message);

                if (batch.Length <= 16)
                {
                    for (int i = 0; i < batch.Length && Changes.Count < MaxQueued; i++)
                    {
                        Changes.Add(batch[i]);
                    }
                }
            }
        }

        /// <summary>启动时自检一次，把探测结果写进日志（单机也会打，方便排查）。</summary>
        internal static void Diagnose()
        {
            EnsureProbed();

            int overloads = 0;
            try
            {
                MethodInfo[] methods = typeof(WorldGeneration).GetMethods(
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                for (int i = 0; i < methods.Length; i++)
                {
                    if (methods[i].Name == "SetBlock")
                    {
                        overloads++;
                    }
                }
            }
            catch
            {
            }

            Plugin.Log.LogInfo("联机方块同步自检：直发=" + _directReady
                               + "（writer=" + (_createWriter != null)
                               + " send=" + (_sendToClients != null)
                               + " struct=" + (_infoType != null)
                               + " put=" + (_putGeneric != null)
                               + " clients=" + (_clientsProp != null)
                               + " v16=" + (_v16Type != null)
                               + " infoCtor=" + (_infoCtor != null)
                               + " v16Ctor=" + (_v16Ctor != null)
                               + " delivery=" + (_unreliable != null)
                               + " msgId=" + _setBlockMsgId + "）"
                               + " Together队列=" + (_queue != null && _flush != null)
                               + "（自身补丁已挂=" + _togetherPatched + "）"
                               + " 液体=" + _fluidReady
                               + "（pack=" + (_packFluidChunk != null)
                               + " coordCtor=" + (_fluidCoordCtor != null) + "）"
                               + " SetBlock重载数=" + overloads);

            SelfTest();
        }

        /// <summary>
        /// 单机也能做的自检：按真实报文格式拼 3 格方块，看 writer 长度对不对（不发送）。
        /// 预期 = 1 字节消息号 + 3 × (2+2+2 字节) = 19。
        /// </summary>
        private static void SelfTest()
        {
            if (!_directReady)
            {
                Plugin.Log.LogInfo("联机方块同步自检：直发不可用，跳过打包测试");
                return;
            }

            try
            {
                object writer = _createWriter.Invoke(null, new object[] { _setBlockMsgId });
                MethodInfo put = _putGeneric.MakeGenericMethod(_infoType);

                for (int i = 0; i < 3; i++)
                {
                    object v16 = _v16Ctor.Invoke(new object[] { (short)(100 + i), (short)(200 + i) });
                    object info = _infoCtor.Invoke(new object[] { v16, (ushort)(10 + i) });
                    put.Invoke(null, new object[] { writer, info });
                }

                PropertyInfo lengthProp = writer.GetType().GetProperty("Length");
                int length = lengthProp != null ? (int)lengthProp.GetValue(writer, null) : -1;

                Plugin.Log.LogInfo("联机方块同步自检：打包 3 格 → writer " + length + " 字节（预期 19）"
                                   + (length == 19 ? "，报文格式正确" : "，格式可能不对"));
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("联机方块同步自检打包失败：" + e.Message);
            }
        }

        /// <summary>进世界后做一次液体打包自检（只打包不发送），确认能取到真实流体数据。</summary>
        private static void SelfTestFluid()
        {
            try
            {
                object coord = _fluidCoordCtor.Invoke(new object[] { (byte)0, (byte)0 });
                object writer = _packFluidChunk.Invoke(null, new object[] { coord });
                if (writer == null)
                {
                    Plugin.Log.LogWarning("联机液体自检：打包返回空");
                    return;
                }

                PropertyInfo lengthProp = writer.GetType().GetProperty("Length");
                int length = lengthProp != null ? (int)lengthProp.GetValue(writer, null) : -1;

                Plugin.Log.LogInfo("联机液体自检：打包流体块 (0,0) → " + length + " 字节"
                                   + (length >= 8 && length <= 4096 ? "，正常（空块 deflate 后就是十几字节）" : "，长度异常"));
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("联机液体自检失败：" + e.Message);
            }
        }

        private static void EnsureProbed()
        {
            if (_probed)
            {
                return;
            }

            _probed = true;

            try
            {
                Assembly asm = FindTogetherAssembly();
                if (asm == null)
                {
                    return;
                }

                _patchType = asm.GetType("Together.WorldGeneration_SetBlock_MultiplayerPatch", false);
                Type netType = asm.GetType("Together.Net", false);
                Type serverMain = asm.GetType("Together.ServerMain", false);
                Type msgIdType = asm.GetType("Together.NetmsgId", false);
                Type extType = asm.GetType("Together.MyLiteNetLibExtensions", false);

                if (_patchType != null)
                {
                    _infoType = _patchType.GetNestedType("ChangedBlockInfo", BindingFlags.Public | BindingFlags.NonPublic);
                    _queue = _patchType.GetMethod(
                        "Prefix", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null,
                        new[] { typeof(WorldGeneration), typeof(Vector2Int), typeof(ushort) }, null);
                    _flush = _patchType.GetMethod(
                        "FlushChangedBlocks", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null,
                        Type.EmptyTypes, null);
                    _changedBlocks = _patchType.GetField("changedBlocks", BindingFlags.Static | BindingFlags.Public);
                    _togetherPatched = TogetherPatchActive(_patchType);
                }

                if (_infoType != null)
                {
                    ConstructorInfo[] ctors = _infoType.GetConstructors();
                    for (int i = 0; i < ctors.Length; i++)
                    {
                        ParameterInfo[] ps = ctors[i].GetParameters();
                        if (ps.Length == 2)
                        {
                            _infoCtor = ctors[i];
                            _v16Type = ps[0].ParameterType;

                            // ctor 的参数是 `in Vector2Int16`，反射拿到的是 byref，需要取出元素类型
                            if (_v16Type.IsByRef)
                            {
                                _v16Type = _v16Type.GetElementType();
                            }

                            break;
                        }
                    }

                    if (_v16Type != null)
                    {
                        ConstructorInfo[] v16Ctors = _v16Type.GetConstructors();
                        for (int i = 0; i < v16Ctors.Length; i++)
                        {
                            ParameterInfo[] ps = v16Ctors[i].GetParameters();
                            if (ps.Length == 2)
                            {
                                _v16Ctor = v16Ctors[i];
                                break;
                            }
                        }
                    }
                }

                if (netType != null)
                {
                    _createWriter = netType.GetMethod("CreateWriter", BindingFlags.Static | BindingFlags.Public, null,
                        new[] { typeof(byte) }, null);

                    MethodInfo[] methods = netType.GetMethods(BindingFlags.Static | BindingFlags.Public);
                    for (int i = 0; i < methods.Length; i++)
                    {
                        MethodInfo m = methods[i];
                        if (m.Name != "Server_SendToClients")
                        {
                            continue;
                        }

                        ParameterInfo[] ps = m.GetParameters();
                        if (ps.Length == 3 && ps[2].ParameterType.Name.StartsWith("IEnumerable"))
                        {
                            _sendToClients = m;

                            // DeliveryMethod 枚举取 Unreliable
                            Type deliveryType = ps[0].ParameterType;
                            if (deliveryType.IsByRef)
                            {
                                deliveryType = deliveryType.GetElementType();
                            }

                            _unreliable = Enum.Parse(deliveryType, "Unreliable");
                            break;
                        }
                    }
                }

                if (msgIdType != null)
                {
                    try
                    {
                        _setBlockMsgId = Convert.ToByte(Enum.Parse(msgIdType, "SetBlock"));
                    }
                    catch
                    {
                    }
                }

                if (extType != null)
                {
                    MethodInfo[] methods = extType.GetMethods(BindingFlags.Static | BindingFlags.Public);
                    for (int i = 0; i < methods.Length; i++)
                    {
                        MethodInfo m = methods[i];
                        if (m.Name == "Put" && m.IsGenericMethodDefinition && m.GetParameters().Length == 2)
                        {
                            _putGeneric = m;
                            break;
                        }
                    }
                }

                if (serverMain != null)
                {
                    _clientsProp = serverMain.GetProperty("AllClientIdsExceptHost", BindingFlags.Static | BindingFlags.Public);
                }

                // 液体：Together.WorldChunkSync._Server_PackFluidChunk(Vector2UInt8)
                Type chunkSync = asm.GetType("Together.WorldChunkSync", false);
                if (chunkSync != null)
                {
                    MethodInfo[] methods = chunkSync.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                    for (int i = 0; i < methods.Length; i++)
                    {
                        if (methods[i].Name != "_Server_PackFluidChunk")
                        {
                            continue;
                        }

                        ParameterInfo[] ps = methods[i].GetParameters();
                        if (ps.Length != 1)
                        {
                            continue;
                        }

                        _packFluidChunk = methods[i];
                        _fluidCoordType = ps[0].ParameterType;
                        if (_fluidCoordType.IsByRef)
                        {
                            _fluidCoordType = _fluidCoordType.GetElementType();
                        }

                        break;
                    }

                    if (_fluidCoordType != null)
                    {
                        ConstructorInfo[] ctors = _fluidCoordType.GetConstructors();
                        for (int i = 0; i < ctors.Length; i++)
                        {
                            ParameterInfo[] ps = ctors[i].GetParameters();
                            if (ps.Length == 2 && ps[0].ParameterType == typeof(byte) && ps[1].ParameterType == typeof(byte))
                            {
                                _fluidCoordCtor = ctors[i];
                                break;
                            }
                        }
                    }
                }

                _fluidReady = _packFluidChunk != null && _fluidCoordCtor != null && _sendToClients != null
                              && _unreliable != null && _clientsProp != null;

                _directReady = _createWriter != null && _sendToClients != null && _unreliable != null
                               && _infoType != null && _v16Type != null && _infoCtor != null && _v16Ctor != null
                               && _putGeneric != null && _clientsProp != null && _setBlockMsgId != 0;

                if (!_directReady && _queue != null)
                {
                    Plugin.Log.LogInfo("联机方块同步：直发不可用，退回 Together 自己的队列");
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("联机方块同步探测失败：" + e.Message);
            }
        }

        private static Assembly FindTogetherAssembly()
        {
            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                string name;
                try
                {
                    name = assemblies[i].GetName().Name;
                }
                catch
                {
                    continue;
                }

                if (name == "CasualtiesMP")
                {
                    return assemblies[i];
                }
            }

            return null;
        }

        /// <summary>Together 的 Prefix 是否已经挂在 SetBlock(Vector2Int, ushort) 上。</summary>
        private static bool TogetherPatchActive(Type patchType)
        {
            try
            {
                MethodInfo target = typeof(WorldGeneration).GetMethod(
                    "SetBlock", new[] { typeof(Vector2Int), typeof(ushort) });
                if (target == null)
                {
                    return false;
                }

                Patches patches = Harmony.GetPatchInfo(target);
                if (patches == null || patches.Prefixes == null)
                {
                    return false;
                }

                foreach (Patch patch in patches.Prefixes)
                {
                    if (patch != null && patch.PatchMethod != null && patch.PatchMethod.DeclaringType == patchType)
                    {
                        return true;
                    }
                }
            }
            catch
            {
            }

            return false;
        }
    }
}
