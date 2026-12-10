using System;
using System.Collections.Generic;
using UnityEngine;

namespace CasualtiesCheatMenu
{
    internal sealed class StateDef
    {
        public string Name;
        public Func<Body, float> Get;
        public Action<Body, float> Set;
        public float Min;
        public float Max;
        public float Default;
        public string Unit;

        /// <summary>游戏每帧重算的字段（血压 / 呼吸 / 免疫 / 负重上限）：直接写会被立刻覆盖，要「锁定」才留得住。</summary>
        public bool Computed;

        public float LockValue;
    }

    /// <summary>所有对游戏的实际操作。只调用游戏自己的方法，不硬编码内部结构。</summary>
    internal static class GameApi
    {
        // 被锁定的「每帧重算」状态：游戏算完之后再写回去
        private static readonly Dictionary<string, StateDef> StateLocks = new Dictionary<string, StateDef>();

        internal static void LockState(StateDef state, float value)
        {
            if (state == null)
            {
                return;
            }

            state.LockValue = value;
            StateLocks[state.Name] = state;
        }

        internal static void UnlockState(StateDef state)
        {
            if (state != null)
            {
                StateLocks.Remove(state.Name);
            }
        }

        internal static bool IsLocked(StateDef state)
        {
            return state != null && StateLocks.ContainsKey(state.Name);
        }

        /// <summary>游戏算完自己的数之后调用：把用户锁定的值写回去（只作用在本地玩家身上）。</summary>
        internal static void ApplyStateLocks(Body body)
        {
            if (body == null || StateLocks.Count == 0)
            {
                return;
            }

            try
            {
                PlayerCamera camera = PlayerCamera.main;
                if (camera == null || camera.body != body)
                {
                    return;
                }

                foreach (StateDef state in StateLocks.Values)
                {
                    state.Set(body, state.LockValue);
                }
            }
            catch
            {
            }
        }

        internal static Body LocalBody
        {
            get
            {
                PlayerCamera camera = PlayerCamera.main;
                return camera != null ? camera.body : null;
            }
        }

        internal static WorldGeneration World
        {
            get { return WorldGeneration.world; }
        }

        internal static bool InRun()
        {
            return LocalBody != null && World != null;
        }

        internal static Vector2 MouseWorld()
        {
            Camera camera = Camera.main;
            if (camera == null)
            {
                return Vector2.zero;
            }

            return camera.ScreenToWorldPoint(Input.mousePosition);
        }

        // ───────────────────────── 身体 ─────────────────────────

        internal static void Heal(Body body)
        {
            if (body == null)
            {
                return;
            }

            body.Heal(false);
            Coagulate(body);
        }

        internal static void Coagulate(Body body)
        {
            if (body == null)
            {
                return;
            }

            Limb[] limbs = body.limbs;
            if (limbs != null)
            {
                for (int i = 0; i < limbs.Length; i++)
                {
                    if (limbs[i] != null)
                    {
                        limbs[i].bleedAmount = 0f;
                    }
                }
            }

            body.internalBleeding = 0f;
        }

        internal static void Feed(Body body)
        {
            if (body == null)
            {
                return;
            }

            body.hunger = 100f;
            body.thirst = 100f;
            body.stamina = 100f;
            body.energy = 100f;
        }

        /// <summary>技能安全上限。游戏里等级超过 40 会崩，统一压在这里。</summary>
        internal const int MaxSkill = 40;

        internal static void SetSkill(Body body, int index, int value)
        {
            if (body == null || body.skills == null)
            {
                return;
            }

            value = Mathf.Clamp(value, 0, MaxSkill);
            Skills skills = body.skills;
            switch (index)
            {
                case 0:
                    skills.STR = value;
                    break;
                case 1:
                    skills.RES = value;
                    break;
                default:
                    skills.INT = value;
                    break;
            }

            skills.UpdateExpBoundaries();
        }

        internal static int GetSkill(Body body, int index)
        {
            if (body == null || body.skills == null)
            {
                return 0;
            }

            switch (index)
            {
                case 0: return body.skills.STR;
                case 1: return body.skills.RES;
                default: return body.skills.INT;
            }
        }

        private static List<StateDef> _states;

        internal static List<StateDef> States()
        {
            // 缓存：以前每次调用都新建列表和委托，导致 UI 里的引用比较永远不相等
            if (_states != null)
            {
                return _states;
            }

            _states = new List<StateDef>
            {
                new StateDef { Name = "心情", Min = -100f, Max = 100f, Default = 0f,
                    Get = delegate(Body b) { return b.happiness; },
                    Set = delegate(Body b, float v) { b.happiness = v; } },
                new StateDef { Name = "饥饿", Min = 0f, Max = 100f, Default = 100f,
                    Get = delegate(Body b) { return b.hunger; },
                    Set = delegate(Body b, float v) { b.hunger = v; } },
                new StateDef { Name = "口渴", Min = 0f, Max = 100f, Default = 100f,
                    Get = delegate(Body b) { return b.thirst; },
                    Set = delegate(Body b, float v) { b.thirst = v; } },
                new StateDef { Name = "体力", Min = 0f, Max = 100f, Default = 100f,
                    Get = delegate(Body b) { return b.stamina; },
                    Set = delegate(Body b, float v) { b.stamina = v; } },
                new StateDef { Name = "精力", Min = 0f, Max = 100f, Default = 100f,
                    Get = delegate(Body b) { return b.energy; },
                    Set = delegate(Body b, float v) { b.energy = v; } },
                new StateDef { Name = "血容量", Min = 0f, Max = 100f, Default = 100f,
                    Get = delegate(Body b) { return b.bloodVolume; },
                    Set = delegate(Body b, float v) { b.bloodVolume = v; } },
                new StateDef { Name = "血氧", Min = 0f, Max = 100f, Default = 100f,
                    Get = delegate(Body b) { return b.bloodOxygen; },
                    Set = delegate(Body b, float v) { b.bloodOxygen = v; } },
                new StateDef { Name = "意识", Min = 0f, Max = 100f, Default = 100f,
                    Get = delegate(Body b) { return b.consciousness; },
                    Set = delegate(Body b, float v) { b.consciousness = v; } },
                new StateDef { Name = "脑健康", Min = 0f, Max = 100f, Default = 100f,
                    Get = delegate(Body b) { return b.brainHealth; },
                    Set = delegate(Body b, float v) { b.brainHealth = v; } },
                new StateDef { Name = "体温", Min = 20f, Max = 45f, Default = 37f, Unit = "°C",
                    Get = delegate(Body b) { return b.temperature; },
                    Set = delegate(Body b, float v) { b.temperature = v; } },
                new StateDef { Name = "疼痛", Min = 0f, Max = 100f, Default = 0f,
                    Get = delegate(Body b) { return b.averagePain; },
                    Set = delegate(Body b, float v) { b.averagePain = v; } },
                new StateDef { Name = "感染", Min = 0f, Max = 100f, Default = 0f,
                    Get = delegate(Body b) { return b.sicknessAmount; },
                    Set = delegate(Body b, float v) { b.sicknessAmount = v; } },
                new StateDef { Name = "辐射", Min = 0f, Max = 100f, Default = 0f,
                    Get = delegate(Body b) { return b.radiationSickness; },
                    Set = delegate(Body b, float v) { b.radiationSickness = v; } },
                new StateDef { Name = "休克", Min = 0f, Max = 100f, Default = 0f,
                    Get = delegate(Body b) { return b.shock; },
                    Set = delegate(Body b, float v) { b.shock = v; } },
                new StateDef { Name = "肾上腺素", Min = 0f, Max = 100f, Default = 0f,
                    Get = delegate(Body b) { return b.adrenaline; },
                    Set = delegate(Body b, float v) { b.adrenaline = v; } },
                new StateDef { Name = "心率", Min = 20f, Max = 200f, Default = 70f, Unit = "bpm",
                    Get = delegate(Body b) { return b.heartRate; },
                    Set = delegate(Body b, float v) { b.heartRate = v; } },
                new StateDef { Name = "血压", Min = 40f, Max = 220f, Default = 120f, Computed = true,
                    Get = delegate(Body b) { return b.bloodPressure; },
                    Set = delegate(Body b, float v) { b.bloodPressure = v; } },
                new StateDef { Name = "呼吸", Min = 0f, Max = 150f, Default = 100f, Computed = true,
                    Get = delegate(Body b) { return b.respiratoryRate; },
                    Set = delegate(Body b, float v) { b.respiratoryRate = v; } },
                new StateDef { Name = "内出血", Min = 0f, Max = 100f, Default = 0f,
                    Get = delegate(Body b) { return b.internalBleeding; },
                    Set = delegate(Body b, float v) { b.internalBleeding = v; } },
                new StateDef { Name = "血胸", Min = 0f, Max = 100f, Default = 0f,
                    Get = delegate(Body b) { return b.hemothorax; },
                    Set = delegate(Body b, float v) { b.hemothorax = v; } },
                new StateDef { Name = "听力", Min = 0f, Max = 100f, Default = 0f,
                    Get = delegate(Body b) { return b.hearingLoss; },
                    Set = delegate(Body b, float v) { b.hearingLoss = v; } },
                new StateDef { Name = "湿身", Min = 0f, Max = 100f, Default = 0f,
                    Get = delegate(Body b) { return b.wetness; },
                    Set = delegate(Body b, float v) { b.wetness = v; } },
                new StateDef { Name = "创伤", Min = 0f, Max = 100f, Default = 0f,
                    Get = delegate(Body b) { return b.traumaAmount; },
                    Set = delegate(Body b, float v) { b.traumaAmount = v; } },
                new StateDef { Name = "恐惧", Min = 0f, Max = 100f, Default = 0f,
                    Get = delegate(Body b) { return b.horrifiedLevel; },
                    Set = delegate(Body b, float v) { b.horrifiedLevel = v; } },
                new StateDef { Name = "专注", Min = 0f, Max = 100f, Default = 0f,
                    Get = delegate(Body b) { return b.focusedLevel; },
                    Set = delegate(Body b, float v) { b.focusedLevel = v; } },
                new StateDef { Name = "脏污", Min = 0f, Max = 100f, Default = 0f,
                    Get = delegate(Body b) { return b.dirtyness; },
                    Set = delegate(Body b, float v) { b.dirtyness = v; } },
                new StateDef { Name = "中毒", Min = 0f, Max = 100f, Default = 0f,
                    Get = delegate(Body b) { return b.venomCurrent; },
                    Set = delegate(Body b, float v) { b.venomCurrent = v; } },
                new StateDef { Name = "中风", Min = 0f, Max = 50f, Default = 0f,
                    Get = delegate(Body b) { return b.strokeAmount; },
                    Set = delegate(Body b, float v) { b.strokeAmount = v; } },
                new StateDef { Name = "心颤", Min = 0f, Max = 1f, Default = 0f,
                    Get = delegate(Body b) { return b.fibrillationProgress; },
                    Set = delegate(Body b, float v) { b.fibrillationProgress = v; } },
                new StateDef { Name = "免疫", Min = 0f, Max = 200f, Default = 100f, Computed = true,
                    Get = delegate(Body b) { return b.immunity; },
                    Set = delegate(Body b, float v) { b.immunity = v; } },
                new StateDef { Name = "负重上限", Min = 5f, Max = 100f, Default = 11f, Computed = true,
                    Get = delegate(Body b) { return b.maxEncumberance; },
                    Set = delegate(Body b, float v) { b.maxEncumberance = v; } },
                new StateDef { Name = "体重偏移", Min = -80f, Max = 100f, Default = 0f,
                    Get = delegate(Body b) { return b.weightOffset; },
                    Set = delegate(Body b, float v) { b.weightOffset = v; } }
            };

            return _states;
        }

        // ───────────────────────── 物品 / 生物 ─────────────────────────

        internal static void ClampSkills(Body body, int cap)
        {
            if (body == null || body.skills == null || cap <= 0)
            {
                return;
            }

            Skills skills = body.skills;
            if (skills.STR > cap)
            {
                skills.STR = cap;
            }

            if (skills.RES > cap)
            {
                skills.RES = cap;
            }

            if (skills.INT > cap)
            {
                skills.INT = cap;
            }
        }

        // ───────────────────────── 义体 ─────────────────────────

        /// <summary>给单条肢体装「操作增强型假肢（PEO）」，会连带下段肢体一起换（和游戏道具一致）。</summary>
        internal static bool EquipProsthetic(Limb limb)
        {
            if (limb == null || limb.body == null)
            {
                return false;
            }

            try
            {
                Limb.ProstheticInfo peo = new Limb.ProstheticInfo
                {
                    hasProsthetic = true,
                    itemId = "peo",
                    forceChange = 0.25f,
                    armorChange = 0.6f,
                    destroyItem = "titaniumsheet",
                    appearancePath = "Sprites/peooverlay",
                    maxHoles = 20,
                    r = 0.361f,
                    g = 0.729f,
                    b = 0.729f
                };

                limb.AttachProsthetic(peo, false);
                return true;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("安装假肢失败：" + e.Message);
                return false;
            }
        }

        /// <summary>
        /// 过层：走游戏自己的「正常过关」入口 WorldGeneration.ContinueRun()。
        /// 它会：关掉过关面板 → 记最深层 → 起 RegenerateWorld 协程（层数 +1）。
        /// 因为它要求玩家在世界底部，所以先把人传到出口再调；联机时由房主触发，
        /// 客机跟 Together 的层同步走，和正常过关完全一致。
        /// </summary>
        internal static bool SkipLayer(out int newLayer)
        {
            newLayer = -1;

            WorldGeneration world = World;
            Body body = LocalBody;
            if (world == null || body == null || !world.worldExists)
            {
                return false;
            }

            try
            {
                // ContinueRun 的判定是 y < -halfHeight + 3.1，这里直接站到出口
                float bottom = -(float)world.halfHeight + 1.5f;
                Vector2 position = new Vector2(body.transform.position.x, bottom);

                bool moved = false;
                if (Mp.InMp && Mp.IsHost)
                {
                    moved = Mp.Teleport(body, position);
                }

                if (!moved)
                {
                    body.transform.position = position;
                    if (PlayerCamera.main != null)
                    {
                        PlayerCamera.main.transform.position = position;
                    }
                }

                world.ContinueRun();
                newLayer = world.biomeDepth + 2;
                return true;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("过层失败：" + e.Message);
                return false;
            }
        }

        /// <summary>把四肢全部换成「操作增强型假肢（PEO）」，与游戏里用道具安装的效果一致。</summary>
        internal static void EquipAllProsthetics(Body body)
        {
            if (body == null || body.limbs == null)
            {
                return;
            }

            Limb.ProstheticInfo peo = new Limb.ProstheticInfo
            {
                hasProsthetic = true,
                itemId = "peo",
                forceChange = 0.25f,
                armorChange = 0.6f,
                destroyItem = "titaniumsheet",
                appearancePath = "Sprites/peooverlay",
                maxHoles = 20,
                r = 0.361f,
                g = 0.729f,
                b = 0.729f
            };

            for (int i = 0; i < body.limbs.Length; i++)
            {
                Limb limb = body.limbs[i];
                if (limb == null || limb.isHead || limb.isVital || limb.isAbdomen)
                {
                    continue;
                }

                if (!limb.isArm && !limb.isLegLimb)
                {
                    continue;
                }

                try
                {
                    limb.AttachProsthetic(peo, false);
                }
                catch (Exception e)
                {
                    Plugin.Log.LogWarning("安装义体失败：" + e.Message);
                }
            }
        }

        /// <summary>四肢是否已经全是 PEO。</summary>
        internal static bool HasFullProsthetics(Body body)
        {
            if (body == null || body.limbs == null)
            {
                return false;
            }

            for (int i = 0; i < body.limbs.Length; i++)
            {
                Limb limb = body.limbs[i];
                if (limb == null || limb.isHead || limb.isVital || limb.isAbdomen)
                {
                    continue;
                }

                if (!limb.isArm && !limb.isLegLimb)
                {
                    continue;
                }

                if (!limb.prostheticInfo.hasProsthetic || limb.prostheticInfo.itemId != "peo")
                {
                    return false;
                }
            }

            return true;
        }

        internal static bool GiveItem(Body target, string itemId, float condition = 1f)
        {
            if (target == null || string.IsNullOrEmpty(itemId))
            {
                return false;
            }

            GameObject go = Utils.Create(itemId, target.transform.position, 0f);
            if (go == null)
            {
                return false;
            }

            Item item = go.GetComponent<Item>();
            if (item == null)
            {
                UnityEngine.Object.Destroy(go);
                return false;
            }

            // 和原版 spawn 的耐久参数一致：0–1，1 = 满耐久
            item.SetCondition(Mathf.Clamp01(condition));
            target.AutoPickUpItem(item);
            return true;
        }

        internal static bool SpawnEntity(Vector2 position, string prefabId)
        {
            if (string.IsNullOrEmpty(prefabId))
            {
                return false;
            }

            GameObject go = Utils.Create(prefabId, position, 0f);
            if (go == null)
            {
                return false;
            }

            Mp.BroadcastSpawn(position, prefabId);
            return true;
        }

        /// <summary>按配方生成一个装满指定液体的容器，掉在指定位置。</summary>
        internal static bool SpawnLiquidContainer(string containerId, List<LiquidMixEntry> mix, Vector2 position)
        {
            return CreateFilledContainer(containerId, mix, position) != null;
        }

        /// <summary>
        /// 按配方直接在玩家脚下造一个装满液体的容器，并收进背包（放不下就留在地上）。
        /// 返回 true 表示容器已经生成；pickedUp=false 表示没塞进背包。
        /// </summary>
        internal static bool GiveLiquidContainer(string containerId, List<LiquidMixEntry> mix, out string message, out bool pickedUp)
        {
            message = null;
            pickedUp = false;

            Body body = LocalBody;
            if (body == null)
            {
                message = "还没有进入游戏";
                return false;
            }

            if (string.IsNullOrEmpty(containerId) || mix == null || mix.Count == 0)
            {
                message = "配方里没有液体";
                return false;
            }

            GameObject go = CreateFilledContainer(containerId, mix, body.transform.position);
            if (go == null)
            {
                message = "生成液体容器失败";
                return false;
            }

            Item item = go.GetComponent<Item>();
            if (item == null)
            {
                UnityEngine.Object.Destroy(go);
                message = "这个容器不是物品，没法给予";
                return false;
            }

            try
            {
                body.AutoPickUpItem(item);
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("给予液体容器失败：" + e.Message);
            }

            try
            {
                if (body.HoldingItem(item))
                {
                    pickedUp = true;
                }
                else
                {
                    Container parent;
                    if (item.TryGetParentContainer(out parent) && parent != null)
                    {
                        pickedUp = true;
                    }
                }
            }
            catch
            {
            }

            if (!pickedUp)
            {
                message = "背包放不下，容器掉在脚边";
            }

            return true;
        }

        /// <summary>生成一个装好液体的容器物品（不负责拾取）。</summary>
        private static GameObject CreateFilledContainer(string containerId, List<LiquidMixEntry> mix, Vector2 position)
        {
            if (string.IsNullOrEmpty(containerId) || mix == null || mix.Count == 0)
            {
                return null;
            }

            GameObject go = Utils.Create(containerId, position, 0f);
            if (go == null)
            {
                return null;
            }

            WaterContainerItem container = go.GetComponent<WaterContainerItem>();
            if (container == null)
            {
                UnityEngine.Object.Destroy(go);
                return null;
            }

            try
            {
                container.stack.Clear();

                for (int i = 0; i < mix.Count; i++)
                {
                    if (mix[i].Amount <= 0f)
                    {
                        continue;
                    }

                    container.AddLiquid(mix[i].LiquidId, mix[i].Amount);
                }

                return go;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("生成液体容器失败：" + e.Message);
                UnityEngine.Object.Destroy(go);
                return null;
            }
        }

        // ───────────────────────── 地形 / 陷阱 ─────────────────────────

        /// <summary>
        /// 破坏鼠标处的东西：优先打实体（陷阱 / 建筑 / 生物），没有实体再挖方块。
        /// keepLoot=true 走游戏自己的破坏流程（有掉落与特效），false 直接移除。
        /// killCreatures 只对「超级破坏（不掉落）」开启。
        /// </summary>
        internal static string BreakBlock(Vector2 worldPosition, bool keepLoot, bool killCreatures)
        {
            string entity = BreakEntitiesAt(worldPosition, keepLoot, killCreatures);
            if (!string.IsNullOrEmpty(entity))
            {
                return entity;
            }

            WorldGeneration world = World;
            if (world == null)
            {
                return null;
            }

            Vector2Int pos;
            ushort block;
            try
            {
                pos = world.WorldToBlockPos(worldPosition);
                block = world.GetBlock(pos);
            }
            catch
            {
                return null;
            }

            if (block == 0)
            {
                return null;
            }

            float damage = 1000000f;
            try
            {
                BlockInfo info = world.GetBlockInfo(block);
                if (info != null && info.health > 0f && !float.IsNaN(info.health))
                {
                    damage = info.health + 1000000f;
                }
            }
            catch
            {
            }

            try
            {
                world.DamageBlock(pos, damage, true, false, !keepLoot);
            }
            catch (Exception e)
            {
                return "方块破坏失败：" + e.Message;
            }

            // 兜底：部分方块（例如不可摧毁合金）有特殊保护，直接置空
            try
            {
                if (world.GetBlock(pos) != 0)
                {
                    world.SetBlock(pos, 0);
                    MpSync.BlockChanged(pos, 0);
                }
            }
            catch
            {
            }

            return keepLoot ? "已挖掘方块" : "已清空方块";
        }

        /// <summary>鼠标处的实体：陷阱、建筑、生物。</summary>
        internal static string BreakEntitiesAt(Vector2 worldPosition, bool keepLoot, bool killCreatures)
        {
            Collider2D[] hits;
            try
            {
                hits = Physics2D.OverlapPointAll(worldPosition);
            }
            catch
            {
                return null;
            }

            if (hits == null)
            {
                return null;
            }

            for (int i = 0; i < hits.Length; i++)
            {
                Collider2D hit = hits[i];
                if (hit == null)
                {
                    continue;
                }

                Body body = hit.GetComponentInParent<Body>();
                if (body != null)
                {
                    if (!killCreatures)
                    {
                        return null;
                    }

                    if (IsProtectedBody(body))
                    {
                        continue;
                    }

                    KillCreature(body);
                    return "已秒杀生物";
                }

                BearTrap bear = hit.GetComponentInParent<BearTrap>();
                if (bear != null)
                {
                    UnityEngine.Object.Destroy(bear.gameObject);
                    return "已破坏捕兽夹";
                }

                FanTrap fan = hit.GetComponentInParent<FanTrap>();
                if (fan != null)
                {
                    UnityEngine.Object.Destroy(fan.gameObject);
                    return "已破坏风扇陷阱";
                }

                BuildingEntity building = hit.GetComponentInParent<BuildingEntity>();
                if (building != null)
                {
                    return BreakBuilding(building, keepLoot);
                }

                Damageable damageable = hit.GetComponentInParent<Damageable>();
                if (damageable != null)
                {
                    damageable.Damage(1000000000f);
                    UnityEngine.Object.Destroy(damageable.gameObject);
                    return "已破坏物体";
                }
            }

            return null;
        }

        private static string BreakBuilding(BuildingEntity building, bool keepLoot)
        {
            string name = !string.IsNullOrEmpty(building.fullName) ? building.fullName : building.id;

            if (!keepLoot)
            {
                UnityEngine.Object.Destroy(building.gameObject);
                return "已清空 " + name;
            }

            bool protectedEntity = building.indestructible;
            try
            {
                building.health = -1f;
                building.CheckDamage();
            }
            catch
            {
            }

            if (protectedEntity)
            {
                UnityEngine.Object.Destroy(building.gameObject);
            }

            return "已破坏 " + name;
        }

        /// <summary>玩家自己、队友、以及带玩家控制器的身体都不参与秒杀。</summary>
        internal static bool IsProtectedBody(Body body)
        {
            if (body == null)
            {
                return true;
            }

            if (body == LocalBody)
            {
                return true;
            }

            if (Mp.IsPlayerBody(body))
            {
                return true;
            }

            try
            {
                return body.GetComponent<PlayerCamera>() != null;
            }
            catch
            {
                return false;
            }
        }

        internal static void KillCreature(Body body)
        {
            if (body == null)
            {
                return;
            }

            try
            {
                body.gameObject.SendMessage("AnimalDeath", SendMessageOptions.DontRequireReceiver);
            }
            catch
            {
            }

            try
            {
                UnityEngine.Object.Destroy(body.gameObject);
            }
            catch
            {
            }
        }

        // ───────────────────────── 商人 ─────────────────────────

        /// <summary>把所有在场商人锁成满好感 + 满额度（60/60）+ 不敌对。</summary>
        internal static void ApplyMerchantFriend()
        {
            if (Time.unscaledTime < _merchantScanAt)
            {
                return;
            }

            _merchantScanAt = Time.unscaledTime + 1f;

            TraderScript[] traders = UnityEngine.Object.FindObjectsOfType<TraderScript>();
            for (int i = 0; i < traders.Length; i++)
            {
                TraderScript trader = traders[i];
                if (trader == null)
                {
                    continue;
                }

                trader.reputation = 200f;
                trader.hostility = 0f;
                trader.totalValueGiven = TraderScript.MAX_VALUE_GIVEN;
                trader.valueGiven = TraderScript.MAX_VALUE_GIVEN;
            }
        }

        private static float _merchantScanAt;

        // ───────────────────────── 背水一战 ─────────────────────────

        private static Body _lastStandBody;
        private static AnimationCurve _lastStandOriginal;
        private static AnimationCurve _alwaysSucceed;

        /// <summary>当前是否已经替换过曲线（用于关闭时只还原一次）。</summary>
        internal static bool LastStandActive
        {
            get { return _lastStandBody != null; }
        }

        /// <summary>
        /// 背水一战的成功率来自 body.lastLastChanceHappiness 这条曲线，
        /// 开启时换成恒等于 1 的曲线，关闭时把原曲线换回去。
        /// </summary>
        internal static void SetLastStand(Body body, bool enabled)        {
            if (enabled && body != null)
            {
                if (_lastStandBody != body)
                {
                    _lastStandBody = body;
                    _lastStandOriginal = body.lastLastChanceHappiness;
                }

                if (_alwaysSucceed == null)
                {
                    _alwaysSucceed = new AnimationCurve(
                        new Keyframe(0f, 1f),
                        new Keyframe(1f, 1f));
                }

                body.lastLastChanceHappiness = _alwaysSucceed;
                return;
            }

            if (_lastStandBody != null && _lastStandOriginal != null)
            {
                _lastStandBody.lastLastChanceHappiness = _lastStandOriginal;
            }

            _lastStandBody = null;
            _lastStandOriginal = null;
        }

        // ───────────────────────── 通用 ─────────────────────────

        internal static void LockStamina(Body body)
        {
            if (body == null)
            {
                return;
            }

            body.stamina = 100f;
        }

        // ───────────────────────── 配方 ─────────────────────────

        internal static List<int> UnlockAllRecipes()
        {
            List<int> indices = new List<int>();
            List<Recipe> recipes = Recipes.recipes;
            if (recipes == null)
            {
                return indices;
            }

            for (int i = 0; i < recipes.Count; i++)
            {
                Recipe recipe = recipes[i];
                if (recipe == null)
                {
                    continue;
                }

                recipe.hasMadeBefore = true;
                recipe.specialKnown = true;
                indices.Add(recipe.index);
            }

            return indices;
        }

        internal static int UnlockRecipe(Recipe recipe)
        {
            if (recipe == null)
            {
                return -1;
            }

            recipe.hasMadeBefore = true;
            recipe.specialKnown = true;
            return recipe.index;
        }

        // ───────────────────────── 穿墙 ─────────────────────────

        internal static bool ToggleNoclip(out bool enabled)
        {
            enabled = false;
            ConsoleScript console = ConsoleScript.instance;
            Body body = LocalBody;
            if (console == null || body == null)
            {
                return false;
            }

            bool on = !console.noClip;
            console.noClip = on;
            console.noClipPos = body.transform.position;

            if (body.rb != null)
            {
                body.rb.simulated = !on;
                if (on)
                {
                    body.rb.velocity = Vector2.zero;
                }
            }

            enabled = on;
            return true;
        }

        internal static bool NoclipOn
        {
            get
            {
                ConsoleScript console = ConsoleScript.instance;
                return console != null && console.noClip;
            }
        }

        // ───────────────────────── 地图编辑 ─────────────────────────

        /// <summary>在鼠标处放置方块（0 = 空气，即清除）；size×size 区域，size 1–5。</summary>
        internal static bool PlaceBlock(Vector2 worldPosition, ushort blockId, int size = 1)
        {
            WorldGeneration world = World;
            if (world == null)
            {
                return false;
            }

            try
            {
                Vector2Int center = world.WorldToBlockPos(worldPosition);
                size = Mathf.Clamp(size, 1, 5);
                int start = -(size - 1) / 2;

                for (int dx = start; dx < start + size; dx++)
                {
                    for (int dy = start; dy < start + size; dy++)
                    {
                        Vector2Int target = new Vector2Int(center.x + dx, center.y + dy);
                        world.SetBlock(target, blockId);
                        MpSync.BlockChanged(target, blockId);
                    }
                }

                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>清除鼠标周围 radius 格圆内的所有液体，返回清掉的格数。</summary>
        internal static int DrainAt(Vector2 worldPosition, int radius)
        {
            WorldGeneration world = World;
            FluidManager fluids = FluidManager.main;
            if (world == null || fluids == null || fluids.fluid == null)
            {
                return 0;
            }

            Vector2Int center;
            try
            {
                center = world.WorldToBlockPos(worldPosition);
            }
            catch
            {
                return 0;
            }

            int width = fluids.fluid.GetLength(0);
            int height = fluids.fluid.GetLength(1);
            int cleared = 0;
            int radiusSqr = radius * radius;

            for (int dx = -radius; dx <= radius; dx++)
            {
                for (int dy = -radius; dy <= radius; dy++)
                {
                    if (dx * dx + dy * dy > radiusSqr)
                    {
                        continue;
                    }

                    int x = center.x + dx;
                    int y = center.y + dy;
                    if (x < 0 || y < 0 || x >= width || y >= height)
                    {
                        continue;
                    }

                    if (fluids.fluid[x, y] != 0)
                    {
                        fluids.fluid[x, y] = 0;
                        MpSync.FluidChanged(x, y);
                        cleared++;
                    }
                }
            }

            return cleared;
        }

        /// <summary>放置液体：size×size 的方块区域，size 1–5。</summary>
        internal static int PlaceLiquid(Vector2 worldPosition, byte fluidId, int size)
        {
            WorldGeneration world = World;
            FluidManager fluids = FluidManager.main;
            if (world == null || fluids == null || fluids.fluid == null)
            {
                return 0;
            }

            Vector2Int center;
            try
            {
                center = world.WorldToBlockPos(worldPosition);
            }
            catch
            {
                return 0;
            }

            size = Mathf.Clamp(size, 1, 5);
            int width = fluids.fluid.GetLength(0);
            int height = fluids.fluid.GetLength(1);
            int start = -(size - 1) / 2;
            int placed = 0;

            for (int dx = start; dx < start + size; dx++)
            {
                for (int dy = start; dy < start + size; dy++)
                {
                    int x = center.x + dx;
                    int y = center.y + dy;
                    if (x < 0 || y < 0 || x >= width || y >= height)
                    {
                        continue;
                    }

                    if (fluids.fluid[x, y] != fluidId)
                    {
                        fluids.fluid[x, y] = fluidId;
                        MpSync.FluidChanged(x, y);
                        placed++;
                    }
                }
            }

            return placed;
        }

        // ───────────────────────── 填弹 ─────────────────────────

        /// <summary>收集玩家身上 + 所有容器/背包里的物品。</summary>
        internal static List<Item> CollectItems(Body body)
        {
            List<Item> result = new List<Item>();
            if (body == null || body.slots == null)
            {
                return result;
            }

            for (int i = 0; i < body.slots.Length; i++)
            {
                Item item = body.GetItem(i);
                if (item != null)
                {
                    AddWithContainers(result, item, 0);
                }
            }

            // 装备在身上的物品（护甲、子弹带、背包等）不在物品栏格子里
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
                        AddWithContainers(result, wearables[j], 0);
                    }
                }
            }

            return result;
        }

        private static void AddWithContainers(List<Item> result, Item item, int depth)
        {
            if (item == null || depth > 3 || result.Contains(item))
            {
                return;
            }

            result.Add(item);

            Container container = item.GetComponent<Container>();
            if (container == null)
            {
                return;
            }

            Transform root = container.transform;
            for (int i = 0; i < root.childCount; i++)
            {
                Item child = root.GetChild(i).GetComponent<Item>();
                if (child != null)
                {
                    AddWithContainers(result, child, depth + 1);
                }
            }
        }

        /// <summary>弹匣模式：优先填子弹最多的弹匣。返回实际填充数。</summary>
        internal static int FillMagazines(Body body, GunScript.AmmoType ammoType, int amount)
        {
            List<Item> items = CollectItems(body);
            List<AmmoScript> magazines = new List<AmmoScript>();
            for (int i = 0; i < items.Count; i++)
            {
                AmmoScript ammo = items[i].GetComponent<AmmoScript>();
                if (ammo != null && ammo.itemType == AmmoScript.AmmoItemType.Magazine
                    && ammo.ammoType == ammoType && ammo.maxRounds > 0)
                {
                    magazines.Add(ammo);
                }
            }

            magazines.Sort(delegate(AmmoScript a, AmmoScript b) { return b.rounds.CompareTo(a.rounds); });

            int remaining = Mathf.Max(0, amount);
            int filled = 0;

            for (int i = 0; i < magazines.Count && remaining > 0; i++)
            {
                AmmoScript mag = magazines[i];
                int need = mag.maxRounds - mag.rounds;
                if (need <= 0)
                {
                    continue;
                }

                int take = Mathf.Min(need, remaining);
                mag.rounds += take;
                remaining -= take;
                filled += take;
            }

            return filled;
        }

        /// <summary>弹带模式：把子弹塞进身上的子弹带（bandolier）。返回实际填充数。</summary>
        internal static int FillBandolier(Body body, GunScript.AmmoType ammoType, int amount)
        {
            if (body == null)
            {
                return 0;
            }

            string roundId = AmmoScript.AmmoTypeToItem(ammoType);
            List<Item> items = CollectItems(body);
            int remaining = Mathf.Max(0, amount);
            int filled = 0;

            for (int i = 0; i < items.Count && remaining > 0; i++)
            {
                Item item = items[i];
                if (item == null || item.id != "bandolier")
                {
                    continue;
                }

                Container container = item.GetComponent<Container>();
                if (container == null)
                {
                    continue;
                }

                while (remaining > 0)
                {
                    GameObject go;
                    try
                    {
                        go = Utils.Create(roundId, item.transform.position, 0f);
                    }
                    catch
                    {
                        break;
                    }

                    Item round = go != null ? go.GetComponent<Item>() : null;
                    if (round == null)
                    {
                        break;
                    }

                    if (container.CanHoldItem(round))
                    {
                        container.LoadItem(round);
                        remaining--;
                        filled++;
                    }
                    else
                    {
                        UnityEngine.Object.Destroy(go);
                        break;
                    }
                }
            }

            return filled;
        }

        // ───────────────────────── 生存类 ─────────────────────────        /// <summary>把体温锁在正常值（37）。</summary>
        internal static void LockTemperature(Body body)
        {
            if (body == null)
            {
                return;
            }

            body.temperature = 37f;
        }

        /// <summary>释放被缠抓植物抓住的玩家（把 grabBody 清空）。</summary>
        private static System.Reflection.FieldInfo _grabField;
        private static float _grabScanAt;

        internal static void ReleaseGrabbers()
        {
            if (Time.unscaledTime < _grabScanAt)
            {
                return;
            }

            _grabScanAt = Time.unscaledTime + 0.5f;

            try
            {
                if (_grabField == null)
                {
                    _grabField = typeof(GrabberPlant).GetField("grabBody",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                }

                if (_grabField == null)
                {
                    return;
                }

                GrabberPlant[] plants = UnityEngine.Object.FindObjectsOfType<GrabberPlant>();
                for (int i = 0; i < plants.Length; i++)
                {
                    if (plants[i] != null && _grabField.GetValue(plants[i]) != null)
                    {
                        _grabField.SetValue(plants[i], null);
                    }
                }
            }
            catch
            {
            }
        }
    }
}
