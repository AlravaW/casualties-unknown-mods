using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace CasualtiesCheatMenu
{
    /// <summary>联机 mod 里的玩家，脱离具体类型后给 UI 用。</summary>
    internal sealed class PlayerProxy
    {
        public object Player;
        public Body Body;
        public string Name;
    }

    /// <summary>
    /// 与 Casualties Together（联机 mod）的桥接。
    /// 全部走反射，不引用 CasualtiesMP.dll —— 没装联机 mod 时插件也能正常单机使用。
    /// </summary>
    internal static class Mp
    {
        internal static bool Present;
        internal static bool InMp;
        internal static bool IsHost;

        internal static bool AllowedToUse
        {
            get { return !InMp || IsHost || ClientCheatsAllowed; }
        }

        /// <summary>
        /// 面板始终能打开；客机在主机没开「允许客户端作弊」时进「本机模式」，
        /// 只有预警/追踪这类纯本地功能可用（不经过主机，也就不会被拒绝）。
        /// </summary>
        internal static bool CanOpenPanel
        {
            get { return true; }
        }

        /// <summary>客机 + 主机没允许客户端作弊 → 只有本机功能。</summary>
        internal static bool EspOnly
        {
            get { return InMp && !IsHost && !ClientCheatsAllowed; }
        }

        /// <summary>房主在多人规则里开了「允许客户端作弊命令」时，客机也能用。</summary>
        internal static bool ClientCheatsAllowed
        {
            get
            {
                if (!Present || !InMp || IsHost)
                {
                    return false;
                }

                try
                {
                    if (_isClientProp != null && !(bool)_isClientProp.GetValue(null))
                    {
                        return false;
                    }

                    object rules = _rulesField != null ? _rulesField.GetValue(null) : null;
                    if (rules != null && _allowClientCheatField != null)
                    {
                        return (bool)_allowClientCheatField.GetValue(rules);
                    }

                    // 兜底：直接问联机 mod 自己（Con.CanCheat() 对客机就等于 AllowClientCheatCommands）
                    if (_canCheatMethod != null)
                    {
                        return (bool)_canCheatMethod.Invoke(null, null);
                    }

                    return false;
                }
                catch
                {
                    return false;
                }
            }
        }

        /// <summary>把当前联机权限状态写进日志，方便排查「客机看不到面板」这类问题。</summary>
        internal static void LogPermission()
        {
            try
            {
                object rules = _rulesField != null ? _rulesField.GetValue(null) : null;
                bool flag = false;
                if (rules != null && _allowClientCheatField != null)
                {
                    flag = (bool)_allowClientCheatField.GetValue(rules);
                }

                Plugin.Log.LogInfo("联机权限：Present=" + Present + " InMp=" + InMp + " IsHost=" + IsHost
                                   + " rules=" + (rules != null) + " AllowClientCheatCommands=" + flag
                                   + " 允许服务器操作=" + AllowedToUse + " 本机模式=" + EspOnly);
            }
            catch
            {
            }
        }

        private static bool _probed;
        private static float _nextProbeAt = -999f;
        private static Assembly _asm;

        private static Type _netType;
        private static Type _scavType;
        private static Type _multiplayerType;
        private static Type _conType;
        private static MethodInfo _sendAdminCommandMethod;
        private static MethodInfo _getCallerMethod;
        private static MethodInfo _canCheatMethod;
        private static FieldInfo _rulesField;
        private static FieldInfo _allowClientCheatField;
        private static PropertyInfo _isClientProp;
        private static Type _netBodyType;
        private static Type _serverMainType;
        private static Type _medicalType;
        private static Type _checkpointType;

        private static PropertyInfo _isRunningProp;
        private static PropertyInfo _isHostProp;
        private static PropertyInfo _allClientsProp;
        private static PropertyInfo _isPlayerProp;
        private static FieldInfo _localPlayerField;
        private static FieldInfo _allLivingField;
        private static FieldInfo _bodyField;
        private static FieldInfo _nameField;
        private static FieldInfo _recipesField;
        private static MethodInfo _instantiateMethod;
        private static MethodInfo _sendHealthMethod;
        private static MethodInfo _sendCraftedMethod;
        private static MethodInfo _teleportMethod;

        internal static void Probe()
        {
            if (!_probed)
            {
                _probed = true;
            }

            if (Present)
            {
                return;
            }

            try
            {
                Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < assemblies.Length; i++)
                {
                    if (assemblies[i].GetName().Name == "CasualtiesMP")
                    {
                        _asm = assemblies[i];
                        break;
                    }
                }

                if (_asm == null)
                {
                    return;
                }

                Resolve();
                Present = true;
                Plugin.Log.LogInfo("检测到联机 mod，已启用联机桥接");
                Refresh();
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("联机桥接探测失败：" + e.Message);
            }
        }

        private static void Resolve()
        {
            const BindingFlags Static = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

            _netType = _asm.GetType("Together.Net");
            _scavType = _asm.GetType("Together.ScavPlayer");
            _netBodyType = _asm.GetType("Together.NetBody");
            _serverMainType = _asm.GetType("Together.ServerMain");
            _medicalType = _asm.GetType("Together.MedicalSync");
            _checkpointType = _asm.GetType("Together.PlayerCheckpoint");
            _conType = _asm.GetType("Together.Con");

            if (_conType != null)
            {
                _sendAdminCommandMethod = _conType.GetMethod("Client_ExecuteAdminCommand", Static);
                _getCallerMethod = _conType.GetMethod("GetCommandCallerPlayer", Static);
            }

            if (_netType != null)
            {
                _isRunningProp = _netType.GetProperty("IsRunning", Static);
                _isHostProp = _netType.GetProperty("IsHost", Static);
                _isClientProp = _netType.GetProperty("IsClient", Static);
            }

            _multiplayerType = _asm.GetType("Together.Multiplayer");
            if (_multiplayerType != null)
            {
                _rulesField = _multiplayerType.GetField("rules", Static);
                if (_rulesField != null)
                {
                    _allowClientCheatField = _rulesField.FieldType.GetField("AllowClientCheatCommands", Instance);
                }
            }

            if (_conType != null)
            {
                _canCheatMethod = _conType.GetMethod("CanCheat", Static);
            }

            if (_scavType != null)
            {
                _localPlayerField = _scavType.GetField("LocalPlayer", Static);
                _allLivingField = _scavType.GetField("AllLivingPlayers", Static);
                _bodyField = _scavType.GetField("body", Instance);
                _nameField = _scavType.GetField("playerName", Instance);
            }

            if (_netBodyType != null)
            {
                _isPlayerProp = _netBodyType.GetProperty("IsPlayer", Instance);
                _recipesField = _netBodyType.GetField("RecipesHasCrafterBefore", Instance);
            }

            if (_serverMainType != null)
            {
                _allClientsProp = _serverMainType.GetProperty("AllClientIdsExceptHost", Static);
                _instantiateMethod = _serverMainType.GetMethod("Server_InstantiateInstance", Static);
            }

            if (_medicalType != null)
            {
                _sendHealthMethod = _medicalType.GetMethod("Server_SendCharacterHealth", Static);
            }

            if (_checkpointType != null)
            {
                _sendCraftedMethod = _checkpointType.GetMethod("SendCrafted", Static);
            }
        }

        internal static void Refresh()
        {
            if (!Present)
            {
                if (Time.unscaledTime >= _nextProbeAt)
                {
                    _nextProbeAt = Time.unscaledTime + 5f;
                    Probe();
                }

                InMp = false;
                IsHost = false;
                return;
            }

            try
            {
                InMp = _isRunningProp != null && (bool)_isRunningProp.GetValue(null);
                IsHost = InMp && _isHostProp != null && (bool)_isHostProp.GetValue(null);
            }
            catch
            {
                InMp = false;
                IsHost = false;
            }
        }

        internal static List<PlayerProxy> Others()
        {
            List<PlayerProxy> list = new List<PlayerProxy>();
            if (!Present || !InMp)
            {
                return list;
            }

            try
            {
                object self = _localPlayerField != null ? _localPlayerField.GetValue(null) : null;
                IList all = _allLivingField != null ? _allLivingField.GetValue(null) as IList : null;
                if (all == null)
                {
                    return list;
                }

                for (int i = 0; i < all.Count; i++)
                {
                    object player = all[i];
                    if (player == null || ReferenceEquals(player, self))
                    {
                        continue;
                    }

                    Body body = _bodyField != null ? _bodyField.GetValue(player) as Body : null;
                    if (body == null)
                    {
                        continue;
                    }

                    string name = _nameField != null ? _nameField.GetValue(player) as string : null;
                    list.Add(new PlayerProxy
                    {
                        Player = player,
                        Body = body,
                        Name = name
                    });
                }
            }
            catch
            {
            }

            return list;
        }

        private static Component GetNetBody(Body body)
        {
            if (!Present || body == null || _netBodyType == null)
            {
                return null;
            }

            try
            {
                return body.GetComponent(_netBodyType);
            }
            catch
            {
                return null;
            }
        }

        /// <summary>这个身体是不是玩家（自己或队友）。</summary>
        internal static bool IsPlayerBody(Body body)
        {
            Component netBody = GetNetBody(body);
            if (netBody == null || _isPlayerProp == null)
            {
                return false;
            }

            try
            {
                return (bool)_isPlayerProp.GetValue(netBody);
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// 联机传送：主机侧走 Together 自己的 ScavPlayer.Server_TeleportCharacter(pos)
        /// （它内部会 SetBodyPosition + 校验目标所在区块，客户端会正确跟随）。
        /// 返回 false 表示没走联机通道，调用方自己改 transform。
        /// </summary>
        internal static bool Teleport(Body body, Vector2 position)
        {
            if (!Present || !InMp || !IsHost || body == null)
            {
                return false;
            }

            try
            {
                object player = null;

                if (body == GameApi.LocalBody)
                {
                    player = _localPlayerField != null ? _localPlayerField.GetValue(null) : null;
                }
                else
                {
                    List<PlayerProxy> others = Others();
                    for (int i = 0; i < others.Count; i++)
                    {
                        if (others[i] != null && others[i].Body == body)
                        {
                            player = others[i].Player;
                            break;
                        }
                    }
                }

                if (player == null)
                {
                    return false;
                }

                if (_teleportMethod == null)
                {
                    _teleportMethod = player.GetType().GetMethod(
                        "Server_TeleportCharacter", new[] { typeof(Vector2) });
                }

                if (_teleportMethod == null)
                {
                    return false;
                }

                _teleportMethod.Invoke(player, new object[] { position });
                return true;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("联机传送失败：" + e.Message);
                return false;
            }
        }

        /// <summary>主机广播一个 prefab 实例（生物/物品）给其他客户端。</summary>
        internal static void BroadcastSpawn(Vector2 position, string prefabId)
        {
            if (!Present || !InMp || !IsHost || string.IsNullOrEmpty(prefabId))
            {
                return;
            }

            try
            {
                if (_instantiateMethod == null || _allClientsProp == null)
                {
                    return;
                }

                object clients = _allClientsProp.GetValue(null);
                _instantiateMethod.Invoke(null, new object[] { position, 0f, prefabId, clients });
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("广播生成失败：" + e.Message);
            }
        }

        /// <summary>主机把某个身体的最新数值强制推给客户端。</summary>
        internal static void PushHealth(Body body)
        {
            if (!Present || !InMp || !IsHost || body == null || _sendHealthMethod == null)
            {
                return;
            }

            try
            {
                Component netBody = GetNetBody(body);
                if (netBody == null)
                {
                    return;
                }

                _sendHealthMethod.Invoke(null, new object[] { netBody, true });
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("推送身体数值失败：" + e.Message);
            }
        }

        /// <summary>主机把配方解锁结果推给指定队友。</summary>
        internal static void UnlockRecipesFor(Body body, List<int> indices)
        {
            if (!Present || !InMp || !IsHost || body == null || indices == null || indices.Count == 0)
            {
                return;
            }

            try
            {
                Component netBody = GetNetBody(body);
                if (netBody == null || _recipesField == null)
                {
                    return;
                }

                IList known = _recipesField.GetValue(netBody) as IList;
                if (known == null)
                {
                    return;
                }

                for (int i = 0; i < indices.Count; i++)
                {
                    if (!known.Contains(indices[i]))
                    {
                        known.Add(indices[i]);
                    }
                }

                if (_sendCraftedMethod != null)
                {
                    _sendCraftedMethod.Invoke(null, new object[] { netBody });
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("推送配方解锁失败：" + e.Message);
            }
        }

        /// <summary>客机把一条管理员命令发给主机执行（走联机 mod 自己的命令通道）。</summary>
        internal static bool SendAdminCommand(string command)
        {
            if (!Present || !InMp || IsHost || string.IsNullOrEmpty(command))
            {
                return false;
            }

            try
            {
                if (_sendAdminCommandMethod == null)
                {
                    return false;
                }

                _sendAdminCommandMethod.Invoke(null, new object[] { command });
                return true;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("发送管理员命令失败：" + e.Message);
                return false;
            }
        }

        /// <summary>主机侧：取出「是谁执行了这条命令」，用于把效果作用到发起者身上。</summary>
        internal static Body GetCommandCallerBody()
        {
            if (!Present)
            {
                return null;
            }

            try
            {
                if (_getCallerMethod == null)
                {
                    return null;
                }

                object player = _getCallerMethod.Invoke(null, null);
                if (player == null)
                {
                    return null;
                }

                return _bodyField != null ? _bodyField.GetValue(player) as Body : null;
            }
            catch
            {
                return null;
            }
        }
    }
}
