using System;
using System.Collections.Generic;

namespace CasualtiesCheatMenu
{
    internal sealed class MapBlockOption
    {
        public ushort Id;
        public string Name;
        public string FullPinyin;
        public string Initials;
    }

    internal sealed class MapLiquidOption
    {
        public byte Id;
        public string Name;
        public UnityEngine.Color Color;
        public string FullPinyin;
        public string Initials;
    }

    /// <summary>地图编辑器用的方块目录（按 ID 枚举游戏自己的方块表）。</summary>
    internal static class MapCatalog
    {
        internal static readonly List<MapBlockOption> Blocks = new List<MapBlockOption>();

        /// <summary>液体表：byte 值来自 FluidManager.LiquidName 的 1–7。</summary>
        internal static readonly List<MapLiquidOption> LiquidsList = new List<MapLiquidOption>();

        private static bool _liquidsBuilt;

        internal static void EnsureLiquids()
        {
            if (_liquidsBuilt)
            {
                return;
            }

            _liquidsBuilt = true;

            AddLiquid(1, "water", new UnityEngine.Color(0.25f, 0.45f, 0.9f));
            AddLiquid(2, "lumalgae", new UnityEngine.Color(0.3f, 0.95f, 0.55f));
            AddLiquid(3, "oil", new UnityEngine.Color(0.15f, 0.12f, 0.1f));
            AddLiquid(4, "sap", new UnityEngine.Color(0.85f, 0.55f, 0.15f));
            AddLiquid(5, "dirtywater", new UnityEngine.Color(0.45f, 0.42f, 0.3f));
            AddLiquid(6, "magma", new UnityEngine.Color(1f, 0.35f, 0.05f));
            AddLiquid(7, "redsludge", new UnityEngine.Color(0.7f, 0.1f, 0.15f));
        }

        private static void AddLiquid(byte id, string key, UnityEngine.Color fallbackColor)
        {
            string name = Locale.GetOther(key);
            if (string.IsNullOrEmpty(name) || name == key)
            {
                name = Catalog.Pretty(key);
            }

            UnityEngine.Color color = fallbackColor;
            try
            {
                LiquidType type;
                if (Liquids.Registry.TryGetValue(key, out type) && type != null)
                {
                    color = type.color;
                }
            }
            catch
            {
            }

            MapLiquidOption option = new MapLiquidOption
            {
                Id = id,
                Name = name,
                Color = color
            };
            option.FullPinyin = Pinyin.ToFull(name);
            option.Initials = Pinyin.ToInitials(name);
            LiquidsList.Add(option);
        }

        private static bool _built;
        private static int _builtWorldId;

        internal static void EnsureBuilt()
        {
            WorldGeneration world = WorldGeneration.world;
            if (world == null)
            {
                return;
            }

            int worldId = world.GetInstanceID();
            if (_built && worldId == _builtWorldId && Blocks.Count > 0)
            {
                return;
            }

            _built = true;
            _builtWorldId = worldId;
            Blocks.Clear();

            try
            {
                for (int id = 0; id <= 255; id++)
                {
                    BlockInfo info = null;
                    try
                    {
                        info = world.GetBlockInfo((ushort)id);
                    }
                    catch
                    {
                        continue;
                    }

                    if (info == null)
                    {
                        continue;
                    }

                    string name = info.name;
                    if (string.IsNullOrEmpty(name))
                    {
                        name = "方块 " + id;
                    }

                    if (id == 0)
                    {
                        name = "空气（清除）";
                    }

                    MapBlockOption option = new MapBlockOption
                    {
                        Id = (ushort)id,
                        Name = name
                    };
                    option.FullPinyin = Pinyin.ToFull(name);
                    option.Initials = Pinyin.ToInitials(name);
                    Blocks.Add(option);
                }

                Plugin.Log.LogInfo("方块目录：" + Blocks.Count + " 种");
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("方块目录构建失败：" + e);
            }
        }
    }
}
