using System.Collections.Generic;
using UnityEngine;

namespace CasualtiesCheatMenu
{
    /// <summary>
    /// 「快捷换弹 / 压子弹」共用的取用与放置逻辑。
    /// 取用优先级：弹带里的(0) → 其他容器里的(1) → 裸放在物品栏/身上的(2)
    /// </summary>
    internal static class Loadout
    {
        internal sealed class Slot
        {
            public Item Item;
            public Container Parent;
            public int Priority;
        }

        /// <summary>收集身上所有可能装着子弹/弹匣的物品（含容器内的子物品）。</summary>
        internal static List<Slot> Collect(Body body, Item exclude)
        {
            List<Slot> result = new List<Slot>();
            HashSet<Item> seen = new HashSet<Item>();

            try
            {
                if (body.slots != null)
                {
                    for (int i = 0; i < body.slots.Length; i++)
                    {
                        Item item = body.GetItem(i);
                        if (item != null && item != exclude)
                        {
                            AddDeep(result, seen, item, null, 2);
                        }
                    }
                }
            }
            catch
            {
            }

            try
            {
                if (body.limbs != null)
                {
                    for (int i = 0; i < body.limbs.Length; i++)
                    {
                        Limb limb = body.limbs[i];
                        if (limb == null)
                        {
                            continue;
                        }

                        List<Item> wearables = limb.GetLimbWearables();
                        if (wearables == null)
                        {
                            continue;
                        }

                        for (int j = 0; j < wearables.Count; j++)
                        {
                            Item wearable = wearables[j];
                            if (wearable != null && wearable != exclude)
                            {
                                AddDeep(result, seen, wearable, null, 2);
                            }
                        }
                    }
                }
            }
            catch
            {
            }

            result.Sort(delegate(Slot a, Slot b) { return a.Priority.CompareTo(b.Priority); });
            return result;
        }

        private static void AddDeep(List<Slot> result, HashSet<Item> seen, Item item, Container parent, int priority)
        {
            if (item == null || !seen.Add(item))
            {
                return;
            }

            result.Add(new Slot { Item = item, Parent = parent, Priority = priority });

            Container container = item.GetComponent<Container>();
            if (container == null)
            {
                return;
            }

            int childPriority = !string.IsNullOrEmpty(item.id) && item.id == "bandolier" ? 0 : 1;

            Transform root = container.transform;
            for (int i = 0; i < root.childCount; i++)
            {
                Item child = root.GetChild(i).GetComponent<Item>();
                if (child != null)
                {
                    AddDeep(result, seen, child, container, childPriority);
                }
            }
        }

        /// <summary>塞回去：先原位，再弹带，再其他容器，最后交给游戏的自动拾取（口袋/腰间）。全放不下就是掉地上。</summary>
        internal static bool TryPlace(Body body, Item item, Container preferred, List<Slot> sources)
        {
            if (item == null)
            {
                return false;
            }

            if (preferred != null && Place(preferred, item))
            {
                return true;
            }

            List<Container> containers = new List<Container>();
            if (sources != null)
            {
                for (int i = 0; i < sources.Count; i++)
                {
                    Slot slot = sources[i];
                    if (slot.Item == null)
                    {
                        continue;
                    }

                    Container container = slot.Item.GetComponent<Container>();
                    if (container == null || container == preferred || containers.Contains(container))
                    {
                        continue;
                    }

                    containers.Add(container);
                }
            }

            containers.Sort(delegate(Container a, Container b) { return IsBandolier(b).CompareTo(IsBandolier(a)); });

            for (int i = 0; i < containers.Count; i++)
            {
                if (Place(containers[i], item))
                {
                    return true;
                }
            }

            try
            {
                body.AutoPickUpItem(item);
            }
            catch
            {
            }

            try
            {
                if (body.HoldingItem(item))
                {
                    return true;
                }

                Container parent;
                if (item.TryGetParentContainer(out parent) && parent != null)
                {
                    return true;
                }
            }
            catch
            {
            }

            return false;
        }

        internal static bool Place(Container container, Item item)
        {
            if (container == null || item == null)
            {
                return false;
            }

            try
            {
                if (!container.CanHoldItem(item))
                {
                    return false;
                }

                container.LoadItem(item);
                Container parent;
                return item.TryGetParentContainer(out parent) && parent == container;
            }
            catch
            {
                return false;
            }
        }

        private static int IsBandolier(Container container)
        {
            Item item = container != null ? container.GetComponent<Item>() : null;
            return item != null && item.id == "bandolier" ? 1 : 0;
        }

        /// <summary>按游戏自己退弹匣的方式造一个弹匣物品（rounds 会被改写成实际弹数）。</summary>
        internal static Item MakeMagazine(string id, Vector3 position, int rounds)
        {
            if (string.IsNullOrEmpty(id) || id == "geofruit")
            {
                return null;
            }

            GameObject go;
            try
            {
                go = Object.Instantiate(Resources.Load(id), position, Quaternion.identity) as GameObject;
            }
            catch
            {
                return null;
            }

            if (go == null)
            {
                return null;
            }

            AmmoScript ammo = go.GetComponent<AmmoScript>();
            if (ammo != null)
            {
                ammo.rounds = Mathf.Clamp(rounds, 0, Mathf.Max(0, ammo.maxRounds));
            }

            return go.GetComponent<Item>();
        }

        internal static string MagazineId(GunScript.AmmoType type)
        {
            try
            {
                return AmmoScript.AmmoTypeToMagazine(type);
            }
            catch
            {
                return null;
            }
        }

        internal static string AmmoName(GunScript.AmmoType type)
        {
            switch (type)
            {
                case GunScript.AmmoType.Rifle: return "步枪";
                case GunScript.AmmoType.Shotgun: return "霰弹";
                default: return "手枪";
            }
        }

        /// <summary>容器是否会因为这件物品（已在里面）而超重 / 单件超限。</summary>
        internal static bool ContainerTooHeavy(Container container, Item item)
        {
            if (container == null || item == null)
            {
                return false;
            }

            try
            {
                if (container.AboveHoldingWeight())
                {
                    return true;
                }

                return item.totalWeight > container.maxWeightPerItem;
            }
            catch
            {
                return false;
            }
        }
    }
}
