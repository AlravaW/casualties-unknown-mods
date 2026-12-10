using System.Collections.Generic;
using UnityEngine;

namespace CasualtiesStorage
{
    /// <summary>
    /// 次元仓库本体：一个挂在隐藏宿主下、随时跟着玩家的「无限容量容器」。
    /// 复用游戏自己的容器 UI（PlayerCamera.OpenContainer），所以拖进拖出、图标、右键菜单全是原生的。
    /// </summary>
    internal static class StorageContainer
    {
        internal static Container Instance;
        internal static Item RootItem;

        private static GameObject _holder;
        private static bool _warned;

        /// <summary>这个 Container 是不是我们的次元仓库。</summary>
        internal static bool IsStorage(Container container)
        {
            return container != null && container == Instance;
        }

        /// <summary>没建就建一个（用原版双肩背包的 prefab 当底子）。容器被游戏销毁后会自动重建并读档。</summary>
        internal static Container Ensure()
        {
            if (Instance != null)
            {
                return Instance;
            }

            Body body = GameApi.LocalBody;
            if (body == null)
            {
                return null;
            }

            GameObject prefab = LoadBasePrefab();
            if (prefab == null)
            {
                if (!_warned)
                {
                    _warned = true;
                    Plugin.Log.LogError("找不到可用的容器 prefab（bigpack / smallpack / duffelbag），次元仓库无法创建");
                }

                return null;
            }

            GameObject go = Object.Instantiate(prefab, body.transform.position, Quaternion.identity);
            go.name = "DimensionalStorage";

            Container container = go.GetComponent<Container>();
            if (container == null)
            {
                Object.Destroy(go);
                return null;
            }

            // 无限容量：LoadItem 里的 CanHoldItem 看这两个值
            container.maxWeight = 1000000f;
            container.maxWeightPerItem = 1000000f;
            container.encumberanceMult = 0f;
            container.tagRestriction = new string[0];
            container.itemsVisible = false;

            // 不可见、不碰物理、不会被捡
            SpriteRenderer renderer = go.GetComponent<SpriteRenderer>();
            if (renderer != null)
            {
                renderer.enabled = false;
            }

            Collider2D[] colliders = go.GetComponentsInChildren<Collider2D>(true);
            for (int i = 0; i < colliders.Length; i++)
            {
                colliders[i].enabled = false;
            }

            Rigidbody2D rigidbody = go.GetComponent<Rigidbody2D>();
            if (rigidbody != null)
            {
                rigidbody.simulated = false;
                rigidbody.bodyType = RigidbodyType2D.Kinematic;
            }

            Wearable wearable = go.GetComponent<Wearable>();
            if (wearable != null)
            {
                wearable.enabled = false;
            }

            if (_holder == null)
            {
                _holder = new GameObject("CasualtiesStorageHolder");
                Object.DontDestroyOnLoad(_holder);
                _holder.hideFlags = HideFlags.HideAndDontSave;
            }

            go.transform.SetParent(_holder.transform, true);

            Instance = container;
            RootItem = go.GetComponent<Item>();
            Plugin.Log.LogInfo("次元仓库容器已创建（base=" + prefab.name + "）");

            // 关键：换层时游戏会销毁世界里的物品（包括我们的容器），重建后必须立刻从存档把东西恢复回来，
            // 否则会拿一个空容器去覆盖存档（1.0.0 就是这么把东西弄丢的）。
            StoragePersistence.OnContainerCreated();

            return container;
        }

        private static GameObject LoadBasePrefab()
        {
            string[] candidates = { "bigpack", "smallpack", "duffelbag", "backpack", "toolbox" };
            for (int i = 0; i < candidates.Length; i++)
            {
                GameObject go = Resources.Load<GameObject>(candidates[i]);
                if (go != null)
                {
                    return go;
                }
            }

            return null;
        }

        /// <summary>容器跟着玩家走：LoadItem 要求距离 &lt; 10 才肯收。</summary>
        internal static void FollowPlayer()
        {
            if (Instance == null)
            {
                return;
            }

            Body body = GameApi.LocalBody;
            if (body == null)
            {
                return;
            }

            Vector3 target = body.transform.position;
            if ((Instance.transform.position - target).sqrMagnitude > 1f)
            {
                Instance.transform.position = target;
            }
        }

        /// <summary>
        /// 把物品塞进仓库，绕开游戏的两条限制：
        /// ① 容器里已经有东西的物品（比如塞满的背包）原版只给个警告就不收了；
        /// ② 重量 / 单件重量上限。
        /// </summary>
        internal static void Attach(Container container, Item item)
        {
            if (container == null || item == null)
            {
                return;
            }

            if (item == RootItem || item.transform.IsChildOf(container.transform))
            {
                return;
            }

            try
            {
                item.transform.SetParent(container.transform, true);
                item.transform.position = container.transform.position;

                if (item.rb != null)
                {
                    item.rb.simulated = false;
                }

                SpriteRenderer renderer = item.GetComponent<SpriteRenderer>();
                if (renderer != null)
                {
                    renderer.enabled = container.itemsVisible;
                    if (container.itemsVisible)
                    {
                        SpriteRenderer containerRenderer = container.GetComponent<SpriteRenderer>();
                        renderer.sortingOrder = containerRenderer != null ? containerRenderer.sortingOrder : renderer.sortingOrder;
                        item.transform.localEulerAngles = new Vector3(0f, 0f, 180f);
                    }
                }

                Wearable wearable = item.GetComponent<Wearable>();
                if (wearable != null)
                {
                    wearable.ClearSprites();
                }

                Container.UpdateItemLight(item.gameObject, !container.itemsVisible);
            }
            catch (System.Exception e)
            {
                Plugin.Log.LogWarning("把物品放进次元仓库失败：" + e.Message);
            }
        }

        /// <summary>当前仓库里的物品（只算顶层）。</summary>
        internal static List<Item> Contents()
        {
            List<Item> result = new List<Item>();
            if (Instance == null)
            {
                return result;
            }

            Transform root = Instance.transform;
            for (int i = 0; i < root.childCount; i++)
            {
                Item item = root.GetChild(i).GetComponent<Item>();
                if (item != null)
                {
                    result.Add(item);
                }
            }

            return result;
        }

        internal static void Toggle()
        {
            PlayerCamera camera = PlayerCamera.main;
            if (camera == null || camera.body == null)
            {
                return;
            }

            if (Instance != null && camera.currentContainer == Instance)
            {
                camera.CloseContainer();
                Plugin.Log.LogInfo("次元仓库已关闭");
                return;
            }

            Container container = Ensure();
            if (container == null)
            {
                return;
            }

            StoragePersistence.LoadIfNeeded();

            container.transform.position = camera.body.transform.position;

            if (Plugin.AutoOpenInventory.Value)
            {
                camera.radialOpen = true;
            }

            camera.OpenContainer(container);
            Plugin.Log.LogInfo("次元仓库已打开（" + Contents().Count + " 件物品）");
        }
    }
}
