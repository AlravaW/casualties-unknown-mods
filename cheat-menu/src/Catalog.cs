using System;
using System.Collections.Generic;
using UnityEngine;

namespace CasualtiesCheatMenu
{
    internal sealed class ItemEntry
    {
        public string Id;
        public string Name;
        public string Category;
        public Sprite Icon;
        public Texture2D IconTexture;
        public string FullPinyin;
        public string Initials;
    }

    internal sealed class EntityEntry
    {
        public string Id;
        public string Name;
        public string Category;
        public Sprite Icon;
        public Texture2D IconTexture;
        public string FullPinyin;
        public string Initials;
    }

    internal sealed class RecipeEntry
    {
        public Recipe Recipe;
        public string Id;
        public string Name;
        public string Category;
        public string FullPinyin;
        public string Initials;
    }

    /// <summary>
    /// 物品 / 生物目录。物品名走游戏自带本地化（Locale.GetItem），
    /// 生物名走 Locale.GetBuilding（含 雪行者、洞穴蜱 等），拿不到就用 ID 兜底。
    /// </summary>
    internal static class Catalog
    {
        internal static readonly List<ItemEntry> Items = new List<ItemEntry>();
        internal static readonly List<EntityEntry> Entities = new List<EntityEntry>();
        internal static readonly List<string> ItemCategories = new List<string>();
        internal static readonly List<string> EntityCategories = new List<string>();

        internal static int ItemVersion;
        internal static int EntityVersion;

        private static GameObject[] _prefabs;
        private static int _itemMetadataCount = -1;
        private static bool _itemFailed;
        private static bool _entityFailed;

        private const string AllLabel = "全部";

        internal static string CategoryLabel(string raw)
        {
            if (string.IsNullOrEmpty(raw))
            {
                return "其他";
            }

            switch (raw.ToLowerInvariant())
            {
                case "all": return AllLabel;
                case "medical": return "医疗";
                case "drug": return "药品";
                case "food": return "食物";
                case "drink": return "饮品";
                case "tools": return "工具";
                case "tool": return "工具";
                case "container": return "容器";
                case "weapon": return "武器";
                case "gun": return "枪械";
                case "ammo": return "弹药";
                case "clothing": return "衣物";
                case "armor": return "护甲";
                case "material": return "材料";
                case "liquid": return "液体";
                case "battery": return "电池";
                case "key": return "钥匙";
                case "misc": return "杂项";
                case "animal": return "动物";
                case "animals": return "动物";
                case "enemy": return "敌人";
                case "enemies": return "敌人";
                case "structure": return "建筑";
                case "structures": return "建筑";
                case "merchants": return "商人";
                case "other": return "其他";
                default: return raw;
            }
        }

        internal static GameObject[] Prefabs()
        {
            if (_prefabs == null)
            {
                _prefabs = Resources.LoadAll<GameObject>(string.Empty);
            }

            return _prefabs;
        }

        internal static void EnsureItems()
        {
            if (_itemFailed)
            {
                return;
            }

            Dictionary<string, ItemInfo> meta = null;
            try
            {
                meta = Item.GlobalItems;
            }
            catch
            {
            }

            int metaCount = meta != null ? meta.Count : 0;
            if (Items.Count > 0 && metaCount == _itemMetadataCount)
            {
                return;
            }

            // 元数据还没加载完（开局前），先不建，等下一帧再看
            if (Items.Count > 0 && metaCount == 0)
            {
                return;
            }

            RebuildItems(meta, metaCount);
        }

        private static void RebuildItems(Dictionary<string, ItemInfo> meta, int metaCount)
        {
            try
            {
                Items.Clear();
                ItemCategories.Clear();
                ItemCategories.Add(AllLabel);

                HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                HashSet<string> cats = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                GameObject[] prefabs = Prefabs();
                for (int i = 0; i < prefabs.Length; i++)
                {
                    GameObject prefab = prefabs[i];
                    if (prefab == null || prefab.GetComponent<Item>() == null)
                    {
                        continue;
                    }

                    string id = prefab.name;
                    if (string.IsNullOrEmpty(id) || !seen.Add(id))
                    {
                        continue;
                    }

                    string name = Locale.GetItem(id);
                    if (string.IsNullOrEmpty(name) || name == id)
                    {
                        name = Pretty(id);
                    }

                    string category = "other";
                    ItemInfo info;
                    if (meta != null && meta.TryGetValue(id, out info) && info != null &&
                        !string.IsNullOrEmpty(info.category))
                    {
                        category = info.category;
                    }

                    cats.Add(category);

                    ItemEntry entry = new ItemEntry
                    {
                        Id = id,
                        Name = name,
                        Category = category,
                        Icon = FindSprite(prefab),
                        IconTexture = FindTexture(prefab)
                    };
                    entry.FullPinyin = Pinyin.ToFull(name);
                    entry.Initials = Pinyin.ToInitials(name);
                    Items.Add(entry);
                }

                Items.Sort(delegate(ItemEntry a, ItemEntry b)
                {
                    int c = string.Compare(a.Category, b.Category, StringComparison.OrdinalIgnoreCase);
                    return c != 0 ? c : string.Compare(a.Name, b.Name, StringComparison.Ordinal);
                });

                List<string> sortedCats = new List<string>(cats);
                sortedCats.Sort(string.CompareOrdinal);
                ItemCategories.AddRange(sortedCats);

                _itemMetadataCount = metaCount;
                ItemVersion++;
                Plugin.Log.LogInfo("物品目录：" + Items.Count + " 件，" + (ItemCategories.Count - 1) + " 个分类");
            }
            catch (Exception e)
            {
                _itemFailed = true;
                Plugin.Log.LogError("物品目录构建失败：" + e);
            }
        }

        internal static void RebuildEntities()
        {
            if (_entityFailed)
            {
                return;
            }

            try
            {
                Entities.Clear();
                EntityCategories.Clear();
                EntityCategories.Add(AllLabel);

                HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                HashSet<string> cats = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                GameObject[] prefabs = Prefabs();
                for (int i = 0; i < prefabs.Length; i++)
                {
                    GameObject prefab = prefabs[i];
                    if (prefab == null)
                    {
                        continue;
                    }

                    BuildingEntity building = prefab.GetComponent<BuildingEntity>();
                    CaveTicks tick = prefab.GetComponent<CaveTicks>();
                    CrystalEnemy crystal = prefab.GetComponent<CrystalEnemy>();
                    TraderScript trader = prefab.GetComponent<TraderScript>();

                    if (building == null && tick == null && crystal == null && trader == null)
                    {
                        continue;
                    }

                    if (prefab.GetComponent<Item>() != null)
                    {
                        continue;
                    }

                    string id = prefab.name;
                    if (string.IsNullOrEmpty(id) || !seen.Add(id))
                    {
                        continue;
                    }

                    string category;
                    if (trader != null)
                    {
                        category = "merchants";
                    }
                    else if (tick != null || crystal != null)
                    {
                        category = "enemies";
                    }
                    else if (building.animal)
                    {
                        category = "animals";
                    }
                    else
                    {
                        category = "structures";
                    }

                    string name = Locale.GetBuilding(id);
                    if (string.IsNullOrEmpty(name) || name == id)
                    {
                        name = Pretty(id);
                    }

                    cats.Add(category);

                    EntityEntry entry = new EntityEntry
                    {
                        Id = id,
                        Name = name,
                        Category = category,
                        Icon = FindSprite(prefab),
                        IconTexture = FindTexture(prefab)
                    };
                    entry.FullPinyin = Pinyin.ToFull(name);
                    entry.Initials = Pinyin.ToInitials(name);
                    Entities.Add(entry);
                }

                Entities.Sort(delegate(EntityEntry a, EntityEntry b)
                {
                    int c = string.Compare(a.Category, b.Category, StringComparison.OrdinalIgnoreCase);
                    return c != 0 ? c : string.Compare(a.Name, b.Name, StringComparison.Ordinal);
                });

                List<string> sortedCats = new List<string>(cats);
                sortedCats.Sort(string.CompareOrdinal);
                EntityCategories.AddRange(sortedCats);

                EntityVersion++;
                Plugin.Log.LogInfo("生物目录：" + Entities.Count + " 种");
            }
            catch (Exception e)
            {
                _entityFailed = true;
                Plugin.Log.LogError("生物目录构建失败：" + e);
            }
        }

        // ───────────────────────── 配方 ─────────────────────────

        internal static readonly List<RecipeEntry> RecipesList = new List<RecipeEntry>();

        internal static string RecipeCategoryLabel(Recipes.RecipeCategory category)
        {
            switch (category)
            {
                case Recipes.RecipeCategory.Materials: return "材料";
                case Recipes.RecipeCategory.Tools: return "工具";
                case Recipes.RecipeCategory.Medicine: return "医疗";
                case Recipes.RecipeCategory.Utilities: return "实用";
                case Recipes.RecipeCategory.Food: return "食物";
                default: return "其他";
            }
        }

        internal static void RebuildRecipes()
        {
            try
            {
                RecipesList.Clear();
                List<Recipe> recipes = Recipes.recipes;
                if (recipes == null)
                {
                    return;
                }

                for (int i = 0; i < recipes.Count; i++)
                {
                    Recipe recipe = recipes[i];
                    if (recipe == null || recipe.result == null)
                    {
                        continue;
                    }

                    string id = recipe.result.id;
                    string name = recipe.result.isLiquid ? Locale.GetOther(id) : Locale.GetItem(id);
                    if (string.IsNullOrEmpty(name) || name == id)
                    {
                        name = Pretty(id);
                    }

                    if (recipe.result.amount > 1)
                    {
                        name = name + " x" + recipe.result.amount;
                    }

                    RecipeEntry entry = new RecipeEntry
                    {
                        Recipe = recipe,
                        Id = id,
                        Name = name,
                        Category = RecipeCategoryLabel(recipe.category)
                    };
                    entry.FullPinyin = Pinyin.ToFull(name);
                    entry.Initials = Pinyin.ToInitials(name);
                    RecipesList.Add(entry);
                }

                Plugin.Log.LogInfo("配方目录：" + RecipesList.Count + " 条");
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("配方目录构建失败：" + e);
            }
        }

        private static Sprite FindSprite(GameObject prefab)
        {
            try
            {
                SpriteRenderer renderer = prefab.GetComponentInChildren<SpriteRenderer>(true);
                return renderer != null ? renderer.sprite : null;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>给其它模块复用的贴图工具。</summary>
        internal static Texture2D FindTextureStatic(GameObject prefab)
        {
            return FindTexture(prefab);
        }

        /// <summary>把精灵切成独立小贴图给 IMGUI 用；贴图不可读时返回 null，列表自动退化为纯文字。</summary>
        private static Texture2D FindTexture(GameObject prefab)
        {
            Sprite sprite = FindSprite(prefab);
            if (sprite == null)
            {
                return null;
            }

            try
            {
                Rect rect = sprite.rect;
                int width = Mathf.RoundToInt(rect.width);
                int height = Mathf.RoundToInt(rect.height);
                if (width <= 0 || height <= 0 || width > 256 || height > 256)
                {
                    return null;
                }

                Texture2D source = sprite.texture;
                if (source == null)
                {
                    return null;
                }

                Color[] pixels = source.GetPixels(Mathf.RoundToInt(rect.x), Mathf.RoundToInt(rect.y), width, height);
                Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
                texture.SetPixels(pixels);
                texture.Apply();
                texture.hideFlags = HideFlags.HideAndDontSave;
                return texture;
            }
            catch
            {
                return null;
            }
        }

        internal static string Pretty(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return "?";
            }

            string text = id.Replace('_', ' ').Trim();
            if (text.Length == 0)
            {
                return id;
            }

            return char.ToUpperInvariant(text[0]) + text.Substring(1);
        }

        /// <summary>拼音搜索：全拼 / 首字母 / 中文 / ID 任一命中即可。</summary>
        internal static bool Match(string query, string name, string fullPinyin, string initials, string id)
        {
            if (string.IsNullOrEmpty(query))
            {
                return true;
            }

            string q = query.Trim().ToLowerInvariant();
            if (q.Length == 0)
            {
                return true;
            }

            if (!string.IsNullOrEmpty(name) && name.ToLowerInvariant().Contains(q))
            {
                return true;
            }

            if (!string.IsNullOrEmpty(fullPinyin) && fullPinyin.Contains(q))
            {
                return true;
            }

            if (!string.IsNullOrEmpty(initials) && initials.Contains(q))
            {
                return true;
            }

            return !string.IsNullOrEmpty(id) && id.ToLowerInvariant().Contains(q);
        }
    }
}
