using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using UnityEngine;

namespace CasualtiesCheatMenu
{
    internal sealed class ContainerEntry
    {
        public string Id;
        public string Name;
        public float Capacity;
        public Texture2D Icon;
        public string FullPinyin;
        public string Initials;
    }

    internal sealed class LiquidOption
    {
        public string Id;
        public string Name;
        public Color Color;
        public string FullPinyin;
        public string Initials;
    }

    internal sealed class LiquidMixEntry
    {
        public string LiquidId;
        public float Amount;
    }

    internal sealed class LiquidRecipe
    {
        public string Name;
        public string ContainerId;
        public readonly List<LiquidMixEntry> Mix = new List<LiquidMixEntry>();

        internal LiquidRecipe Clone()
        {
            LiquidRecipe copy = new LiquidRecipe();
            copy.Name = Name;
            copy.ContainerId = ContainerId;
            for (int i = 0; i < Mix.Count; i++)
            {
                copy.Mix.Add(new LiquidMixEntry { LiquidId = Mix[i].LiquidId, Amount = Mix[i].Amount });
            }

            return copy;
        }
    }

    /// <summary>液体编辑器用的目录：可装液体的容器、液体种类、保存的配方。</summary>
    internal static class LiquidCatalog
    {
        internal static readonly List<ContainerEntry> Containers = new List<ContainerEntry>();
        internal static readonly List<LiquidOption> Options = new List<LiquidOption>();
        internal static readonly List<LiquidRecipe> Recipes = new List<LiquidRecipe>();

        private static bool _built;
        private static bool _recipesLoaded;
        private static float _lastAttemptAt = -999f;
        private static int _withComponent;
        private static int _withCapacity;

        internal static string RecipePath
        {
            get { return Path.Combine(Paths.ConfigPath, "CasualtiesCheatMenu", "liquid-recipes.txt"); }
        }

        internal static void EnsureBuilt()
        {
            // 主菜单时物品元数据可能还没加载好，容器会是空的；进游戏后再重试，但别每帧都重建
            if (_built && Containers.Count > 0)
            {
                return;
            }

            if (Time.unscaledTime - _lastAttemptAt < 5f)
            {
                return;
            }

            _lastAttemptAt = Time.unscaledTime;
            _built = true;

            try
            {
                BuildContainers();
                BuildLiquids();
                Plugin.Log.LogInfo("液体目录：容器 " + Containers.Count + " 种（有容器组件 " + _withComponent +
                                   "，已知容量 " + _withCapacity + "），液体 " + Options.Count + " 种");
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("液体目录构建失败：" + e);
            }
        }

        private static void BuildContainers()
        {
            Containers.Clear();
            _withComponent = 0;
            _withCapacity = 0;
            Dictionary<string, ItemInfo> meta = null;
            try
            {
                meta = Item.GlobalItems;
            }
            catch
            {
            }

            GameObject[] prefabs = Catalog.Prefabs();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < prefabs.Length; i++)
            {
                GameObject prefab = prefabs[i];
                if (prefab == null || prefab.GetComponent<WaterContainerItem>() == null)
                {
                    continue;
                }

                string id = prefab.name;
                if (string.IsNullOrEmpty(id) || !seen.Add(id))
                {
                    continue;
                }

                _withComponent++;

                float capacity = 0f;
                ItemInfo info;
                if (meta != null && meta.TryGetValue(id, out info))
                {
                    LiquidItemInfo liquid = info as LiquidItemInfo;
                    if (liquid != null)
                    {
                        capacity = liquid.capacity;
                    }
                }

                // 大小写不一致时再试一次小写键
                if (capacity <= 0f && meta != null && meta.TryGetValue(id.ToLowerInvariant(), out info))
                {
                    LiquidItemInfo liquid = info as LiquidItemInfo;
                    if (liquid != null)
                    {
                        capacity = liquid.capacity;
                    }
                }

                WaterContainerItem container = prefab.GetComponent<WaterContainerItem>();
                if (capacity <= 0f && container != null)
                {
                    try
                    {
                        capacity = container.Capacity;
                    }
                    catch
                    {
                    }
                }

                if (capacity > 0f)
                {
                    _withCapacity++;
                }

                if (capacity <= 0f)
                {
                    continue;
                }

                string name = Locale.GetItem(id);
                if (string.IsNullOrEmpty(name) || name == id)
                {
                    name = Catalog.Pretty(id);
                }

                Containers.Add(new ContainerEntry
                {
                    Id = id,
                    Name = name,
                    Capacity = capacity,
                    Icon = Catalog.FindTextureStatic(prefab),
                    FullPinyin = Pinyin.ToFull(name),
                    Initials = Pinyin.ToInitials(name)
                });
            }

            Containers.Sort(delegate(ContainerEntry a, ContainerEntry b)
            {
                return string.Compare(a.Name, b.Name, StringComparison.Ordinal);
            });
        }

        private static void BuildLiquids()
        {
            Options.Clear();

            foreach (KeyValuePair<string, LiquidType> pair in Liquids.Registry)
            {
                LiquidType type = pair.Value;
                if (type == null || string.IsNullOrEmpty(pair.Key))
                {
                    continue;
                }

                string name = type.localeFromItem
                    ? Locale.GetItem(type.localeName)
                    : Locale.GetOther(type.localeName);

                if (string.IsNullOrEmpty(name) || name == type.localeName)
                {
                    name = Catalog.Pretty(pair.Key);
                }

                Options.Add(new LiquidOption
                {
                    Id = pair.Key,
                    Name = name,
                    Color = type.color,
                    FullPinyin = Pinyin.ToFull(name),
                    Initials = Pinyin.ToInitials(name)
                });
            }

            Options.Sort(delegate(LiquidOption a, LiquidOption b)
            {
                return string.Compare(a.Name, b.Name, StringComparison.Ordinal);
            });
        }

        internal static ContainerEntry FindContainer(string id)
        {
            for (int i = 0; i < Containers.Count; i++)
            {
                if (Containers[i].Id == id)
                {
                    return Containers[i];
                }
            }

            return null;
        }

        internal static LiquidOption FindLiquid(string id)
        {
            for (int i = 0; i < Options.Count; i++)
            {
                if (Options[i].Id == id)
                {
                    return Options[i];
                }
            }

            return null;
        }

        // ───────────────────────── 配方文件 ─────────────────────────

        internal static void EnsureRecipesLoaded()
        {
            if (_recipesLoaded)
            {
                return;
            }

            _recipesLoaded = true;
            Recipes.Clear();

            try
            {
                if (!File.Exists(RecipePath))
                {
                    return;
                }

                string[] lines = File.ReadAllLines(RecipePath);
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i].Trim();
                    if (line.Length == 0 || line[0] == '#')
                    {
                        continue;
                    }

                    LiquidRecipe recipe = ParseRecipe(line);
                    if (recipe != null)
                    {
                        Recipes.Add(recipe);
                    }
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("读取液体配方失败：" + e.Message);
            }
        }

        private static LiquidRecipe ParseRecipe(string line)
        {
            string[] parts = line.Split('|');
            if (parts.Length < 3)
            {
                return null;
            }

            LiquidRecipe recipe = new LiquidRecipe
            {
                Name = parts[0].Trim(),
                ContainerId = parts[1].Trim()
            };

            string[] items = parts[2].Split(',');
            for (int i = 0; i < items.Length; i++)
            {
                string item = items[i].Trim();
                if (item.Length == 0)
                {
                    continue;
                }

                int colon = item.LastIndexOf(':');
                if (colon <= 0)
                {
                    continue;
                }

                string id = item.Substring(0, colon).Trim();
                float amount;
                if (!float.TryParse(item.Substring(colon + 1), out amount) || amount <= 0f)
                {
                    continue;
                }

                recipe.Mix.Add(new LiquidMixEntry { LiquidId = id, Amount = amount });
            }

            return recipe.Mix.Count > 0 ? recipe : null;
        }

        internal static void SaveRecipes()
        {
            try
            {
                string dir = Path.GetDirectoryName(RecipePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                List<string> lines = new List<string>();
                lines.Add("# 未知伤亡作弊菜单 · 液体配方");
                lines.Add("# 格式：名称|容器ID|液体ID:毫升,液体ID:毫升");

                for (int i = 0; i < Recipes.Count; i++)
                {
                    LiquidRecipe recipe = Recipes[i];
                    string mix = string.Empty;
                    for (int j = 0; j < recipe.Mix.Count; j++)
                    {
                        if (j > 0)
                        {
                            mix += ",";
                        }

                        mix += recipe.Mix[j].LiquidId + ":" + recipe.Mix[j].Amount.ToString("0.##");
                    }

                    lines.Add(recipe.Name.Replace('|', '/') + "|" + recipe.ContainerId + "|" + mix);
                }

                File.WriteAllLines(RecipePath, lines.ToArray());
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("保存液体配方失败：" + e.Message);
            }
        }

        internal static void AddRecipe(string name, string containerId, List<LiquidMixEntry> mix)
        {
            EnsureRecipesLoaded();

            for (int i = Recipes.Count - 1; i >= 0; i--)
            {
                if (Recipes[i].Name == name)
                {
                    Recipes.RemoveAt(i);
                }
            }

            LiquidRecipe recipe = new LiquidRecipe { Name = name, ContainerId = containerId };
            for (int i = 0; i < mix.Count; i++)
            {
                recipe.Mix.Add(new LiquidMixEntry { LiquidId = mix[i].LiquidId, Amount = mix[i].Amount });
            }

            Recipes.Insert(0, recipe);
            SaveRecipes();
        }

        internal static void RemoveRecipe(int index)
        {
            if (index < 0 || index >= Recipes.Count)
            {
                return;
            }

            Recipes.RemoveAt(index);
            SaveRecipes();
        }
    }
}
