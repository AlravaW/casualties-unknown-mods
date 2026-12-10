using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesCheatMenu
{
    [BepInPlugin(Guid, Name, Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "cu.cheatmenu.zh";
        public const string Name = "未知伤亡 · 作弊菜单";
        public const string Version = "1.22.3";

        internal static ManualLogSource Log;
        internal static ConfigEntry<KeyCode> ToggleKey;
        internal static ConfigEntry<KeyCode> QuickReloadKey;
        internal static ConfigEntry<KeyCode> PressAmmoKey;
        internal static ConfigEntry<KeyCode> TeleportKey;
        internal static ConfigEntry<string> Theme;
        internal static ConfigEntry<float> TempAuraRadius;
        internal static ConfigEntry<bool> AutoOpen;
        internal static ConfigEntry<bool> HideGameUi;
        internal static ConfigEntry<float> InfiniteAmmoInterval;
        internal static ConfigEntry<bool> EspDebug;
        internal static ConfigEntry<float> EspRange;
        internal static ConfigEntry<string> EspDisabled;
        internal static ConfigEntry<int> SkillCap;

        private void Awake()
        {
            Log = Logger;
            ToggleKey = Config.Bind("General", "ToggleKey", KeyCode.F8, "打开 / 关闭作弊菜单的按键");
            QuickReloadKey = Config.Bind("General", "QuickReloadKey", KeyCode.F7,
                "快捷换弹的按键（面板里打开「快捷换弹」后生效；0.3 秒冷却）");
            PressAmmoKey = Config.Bind("General", "PressAmmoKey", KeyCode.F9,
                "压子弹的按键（面板里打开「压子弹」后生效；一次压满一个弹匣）");
            TeleportKey = Config.Bind("General", "TeleportKey", KeyCode.F6,
                "鼠标快捷传送的按键（传送页里打开「鼠标快捷传送」后生效）");
            Theme = Config.Bind("General", "Theme", "dark",
                "界面主题：dark = 深色（石墨 + 金），light = 浅色（米黄 + 低饱和红）。也可以在面板右上角一键切换");
            TempAuraRadius = Config.Bind("General", "TempAuraRadius", 30f,
                "扩展光环的半径（格），5–200");
            Ui.SetTheme(Theme.Value);
            AutoOpen = Config.Bind("General", "AutoOpen", false, "启动时自动打开菜单（调试用）");
            HideGameUi = Config.Bind("General", "HideGameUi", true, "菜单打开时隐藏游戏 HUD（否则会被 UGUI 盖住）");
            InfiniteAmmoInterval = Config.Bind("General", "InfiniteAmmoInterval", 0.5f,
                "无限子弹时，泵动/栓动枪两次射击之间的上膛间隔（秒），0.1–3.0");
            EspDebug = Config.Bind("General", "EspDebug", false, "透视自检：在主菜单画一条洋红线（排查渲染用）");
            EspRange = Config.Bind("General", "EspRange", 60f, "透视预警范围（世界单位，10–600）");
            EspDisabled = Config.Bind("General", "EspDisabled", string.Empty,
                "不追踪的类别（逗号分隔，由面板的「追踪筛选」自动维护）");
            Esp.LoadDisabled(EspDisabled.Value);
            SkillCap = Config.Bind("General", "SkillCap", GameApi.MaxSkill,
                "技能等级上限（游戏里超过 40 会崩溃，默认压到 40；填 0 表示不限制）");

            Mp.Probe();

            GameObject host = new GameObject("CasualtiesCheatMenuHost");
            UnityEngine.Object.DontDestroyOnLoad(host);
            host.hideFlags = HideFlags.HideAndDontSave;
            host.AddComponent<CheatMenuBehaviour>();

            try
            {
                Harmony harmony = new Harmony(Guid);
                TryPatch(harmony, typeof(PatchHandleInput));
                TryPatch(harmony, typeof(PatchHandleAttacks));
                TryPatch(harmony, typeof(PatchHandleDragging));
                TryPatch(harmony, typeof(PatchInfiniteAmmo));
                TryPatch(harmony, typeof(PatchCraftAlways));
                TryPatch(harmony, typeof(PatchNoMaterials));
                TryPatch(harmony, typeof(PatchConsumeNothing));
                TryPatch(harmony, typeof(PatchTradePrice));
                TryPatch(harmony, typeof(PatchHaggle));
                TryPatch(harmony, typeof(PatchNoRecoil));
                TryPatch(harmony, typeof(PatchRegisterCommands));
                TryPatch(harmony, typeof(PatchNoRagdoll));
                TryPatch(harmony, typeof(PatchNoImpactDamage));
                TryPatch(harmony, typeof(PatchTurretBlind));
                TryPatch(harmony, typeof(PatchNoJam));
                TryPatch(harmony, typeof(PatchStateLockCirculation));
                TryPatch(harmony, typeof(PatchStateLockPeriodic));
                Log.LogInfo("Harmony 补丁处理完毕");
            }
            catch (Exception e)
            {
                Log.LogError("Harmony 初始化失败：" + e);
            }

            MpSync.Diagnose();
            Keys.Init();
            Log.LogInfo("作弊菜单已加载，按键 " + ToggleKey.Value + "（快捷换弹 " + QuickReloadKey.Value
                        + "，压子弹 " + PressAmmoKey.Value + "）");
            StartCoroutine(Diagnose());
        }

        /// <summary>调试用：把所有带 BuildingEntity 的 prefab 及其组件打出来。</summary>
        private static void DumpPrefabComponents(GameObject[] prefabs)
        {
            int dumped = 0;
            for (int i = 0; i < prefabs.Length && dumped < 90; i++)
            {
                GameObject prefab = prefabs[i];
                if (prefab == null)
                {
                    continue;
                }

                BuildingEntity building = prefab.GetComponent<BuildingEntity>();
                if (building == null)
                {
                    continue;
                }

                Component[] components = prefab.GetComponents<Component>();
                string list = string.Empty;
                for (int c = 0; c < components.Length; c++)
                {
                    if (components[c] == null)
                    {
                        continue;
                    }

                    list += components[c].GetType().Name + " ";
                }

                Log.LogInfo("PREFAB " + prefab.name + " animal=" + building.animal + " :: " + list.Trim());
                dumped++;
            }
        }

        private static void TryPatch(Harmony harmony, Type type)
        {
            try
            {
                harmony.PatchAll(type);
                Log.LogInfo("补丁已应用：" + type.Name);
            }
            catch (Exception e)
            {
                Log.LogError("补丁失败 " + type.Name + "：" + e.Message);
            }
        }

        /// <summary>启动自检：确认资源扫描与中文名管线正常，方便排查问题。</summary>
        private System.Collections.IEnumerator Diagnose()
        {
            yield return new WaitForSeconds(3f);

            try
            {
                GameObject[] prefabs = Resources.LoadAll<GameObject>(string.Empty);
                int itemCount = 0;
                int traderCount = 0;
                for (int i = 0; i < prefabs.Length; i++)
                {
                    if (prefabs[i] == null)
                    {
                        continue;
                    }

                    if (prefabs[i].GetComponent<Item>() != null)
                    {
                        itemCount++;
                    }

                    if (prefabs[i].GetComponent<TraderScript>() != null)
                    {
                        traderCount++;
                    }
                }

                string bandage = Locale.GetItem("bandage");
                string strider = Locale.GetBuilding("snowstrider");
                Log.LogInfo("自检：资源 " + prefabs.Length + " 个，其中物品 prefab " + itemCount +
                            "，商人 prefab " + traderCount +
                            "；中文名 bandage=" + bandage + "，snowstrider=" + strider);
                Log.LogInfo("自检：拼音 水桶=" + Pinyin.ToFull("水桶") + " / " + Pinyin.ToInitials("水桶") +
                            "，医疗箱=" + Pinyin.ToFull("医疗箱"));

                LiquidCatalog.EnsureBuilt();
                if (LiquidCatalog.Options.Count > 0)
                {
                    LiquidOption sample = LiquidCatalog.Options[0];
                    Log.LogInfo("自检：液体 " + LiquidCatalog.Options.Count + " 种，示例「" + sample.Name +
                                "」= " + sample.FullPinyin + " / " + sample.Initials);
                }

                if (EspDebug != null && EspDebug.Value)
                {
                    DumpPrefabComponents(prefabs);
                }
            }
            catch (Exception e)
            {
                Log.LogWarning("自检失败：" + e.Message);
            }
        }
    }

    /// <summary>所有开关的共享状态，供 Harmony 补丁读取。</summary>
    internal static class Toggles
    {
        internal static bool InfiniteAmmo;
        internal static bool CraftAlways;
        internal static bool NoMaterials;
        internal static bool AutoMarksman;
        internal static bool MerchantFriend;
        internal static bool NoRecoil;
        internal static bool NoRagdoll;
        internal static bool TurretBlind;
        internal static bool NoJam;
    }

    /// <summary>
    /// 每帧重算的状态（血压 / 呼吸 / 免疫 / 负重上限）：游戏算完后把用户锁定的值写回去。
    /// HandleCirculation 管血压+呼吸，HandlePeriodicChecks 管免疫+负重上限。
    /// </summary>
    [HarmonyPatch(typeof(Body), "HandleCirculation")]
    internal static class PatchStateLockCirculation
    {
        private static void Postfix(Body __instance)
        {
            GameApi.ApplyStateLocks(__instance);
        }
    }

    [HarmonyPatch(typeof(Body), "HandlePeriodicChecks")]
    internal static class PatchStateLockPeriodic
    {
        private static void Postfix(Body __instance)
        {
            GameApi.ApplyStateLocks(__instance);
        }
    }

    /// <summary>
    /// 不卡壳：GunScript.Fire / 拉栓都用 JamChance() 判定，直接把它压成 0。
    /// 影响：射速不会因为耐久低/枪进水而卡壳；耐久和湿身的其它效果照常。
    /// </summary>
    [HarmonyPatch(typeof(GunScript), "JamChance")]
    internal static class PatchNoJam
    {
        private static void Postfix(ref float __result)
        {
            if (Toggles.NoJam)
            {
                __result = 0f;
            }
        }
    }

    /// <summary>
    /// 炮塔不检测：炮塔 Update 里用 `body.temperature &lt;= 32f` 判断「看不见」，
    /// 这里在它 Update 期间把本机玩家体温临时按到 30°C，本帧结束时（LateUpdate）还原。
    /// 这样炮塔永远读不到「体温正常」的玩家，不会响也不会开火；自身温度不会真的被改掉。
    /// </summary>
    [HarmonyPatch(typeof(TurretScript), "Update")]
    internal static class PatchTurretBlind
    {
        private static bool _lowered;
        private static float _saved;
        private static int _frame = -1;

        private static void Prefix()
        {
            if (!Toggles.TurretBlind)
            {
                return;
            }

            Body body = GameApi.LocalBody;
            if (body == null)
            {
                return;
            }

            if (_frame != Time.frameCount)
            {
                _frame = Time.frameCount;
                _saved = body.temperature;
            }

            body.temperature = 30f;
            _lowered = true;
        }

        /// <summary>由 CheatMenuBehaviour.LateUpdate 调用：所有炮塔 Update 跑完再还原。</summary>
        internal static void Restore()
        {
            if (!_lowered)
            {
                return;
            }

            _lowered = false;
            try
            {
                Body body = GameApi.LocalBody;
                if (body != null)
                {
                    body.temperature = _saved;
                }
            }
            catch
            {
            }
        }
    }

    [HarmonyPatch(typeof(Body), "Ragdoll")]
    internal static class PatchNoRagdoll
    {
        private static bool Prefix(Body __instance)
        {
            if (!Toggles.NoRagdoll || __instance == null)
            {
                return true;
            }

            // 只保护自己（光环只作用于体温）
            return __instance != GameApi.LocalBody;
        }
    }

    [HarmonyPatch(typeof(Limb), "ImpactDamage")]
    internal static class PatchNoImpactDamage
    {
        private static bool Prefix(Limb __instance)
        {
            if (!Toggles.NoRagdoll || __instance == null)
            {
                return true;
            }

            return __instance.body != GameApi.LocalBody;
        }
    }

    [HarmonyPatch(typeof(TraderScript), "ItemPrice")]
    internal static class PatchTradePrice
    {
        private static void Postfix(ref int __result)
        {
            if (Toggles.MerchantFriend)
            {
                __result = 0;
            }
        }
    }

    [HarmonyPatch(typeof(TraderScript), "TryHaggle")]
    internal static class PatchHaggle
    {
        private static bool Prefix(TraderScript __instance)
        {
            if (!Toggles.MerchantFriend || __instance == null)
            {
                return true;
            }

            // 换肢体那类商人保持原版逻辑
            if (__instance.character == 2)
            {
                return true;
            }

            try
            {
                __instance.haggleAmount++;
                float gain = 25f / Mathf.Max(1f, __instance.haggleAmount);
                __instance.reputation += gain;

                Body body = GameApi.LocalBody;
                if (body != null && body.skills != null && __instance.haggleAmount < 8f)
                {
                    body.skills.AddExp(2, 2.5f);
                }

                if (__instance.talker != null)
                {
                    __instance.talker.Talk(Locale.GetCharacter("traderhagglesuccess", __instance.character));
                }
            }
            catch
            {
            }

            return false;
        }
    }

    [HarmonyPatch(typeof(GunScript), "Fire")]
    internal static class PatchNoRecoil
    {
        private static GunScript _gun;
        private static float _saved;

        private static void Prefix(GunScript __instance)
        {
            if (!Toggles.NoRecoil || __instance == null)
            {
                return;
            }

            _gun = __instance;
            _saved = __instance.knockBack;
            __instance.knockBack = 0f;
        }

        private static void Postfix(GunScript __instance)
        {
            if (_gun == null || __instance == null)
            {
                return;
            }

            __instance.knockBack = _saved;
            _gun = null;
        }
    }

    [HarmonyPatch(typeof(GunScript), "Fire")]
    internal static class PatchInfiniteAmmo
    {
        private sealed class PendingCycle
        {
            public GunScript Gun;
            public float At;
        }

        private static readonly Dictionary<int, PendingCycle> Pending = new Dictionary<int, PendingCycle>();

        private static void Postfix(GunScript __instance)
        {
            if (!Toggles.InfiniteAmmo || __instance == null)
            {
                return;
            }

            try
            {
                // 无限弹药：只负责补满，不干预游戏自己的射击节奏
                __instance.roundsInMag = Mathf.Max(1, __instance.magCapacity);
                __instance.hasMag = true;

                Item item = __instance.GetComponent<Item>();
                if (item != null && item.condition < 0.5f)
                {
                    item.condition = 1f;
                }

                // 泵动 / 栓动：游戏原本要求手动上膛，这里按可调间隔自动循环
                if (__instance.firingMode == GunScript.FiringMode.Pump)
                {
                    float delay = Plugin.InfiniteAmmoInterval != null
                        ? Plugin.InfiniteAmmoInterval.Value
                        : 0.5f;
                    delay = Mathf.Clamp(delay, 0.1f, 3f);

                    int id = __instance.GetInstanceID();
                    PendingCycle cycle;
                    if (!Pending.TryGetValue(id, out cycle))
                    {
                        cycle = new PendingCycle();
                        cycle.Gun = __instance;
                        Pending[id] = cycle;
                    }

                    cycle.At = Time.time + delay;
                    __instance.firingPinStruck = true;
                }
            }
            catch
            {
            }
        }

        /// <summary>每帧推进泵动枪的上膛计时。</summary>
        internal static void Tick()
        {
            if (!Toggles.InfiniteAmmo)
            {
                if (Pending.Count > 0)
                {
                    // 关掉无限子弹时把还卡在"待上膛"状态的枪放开，避免扳机被锁住
                    foreach (KeyValuePair<int, PendingCycle> pair in Pending)
                    {
                        try
                        {
                            if (pair.Value.Gun != null)
                            {
                                pair.Value.Gun.firingPinStruck = false;
                            }
                        }
                        catch
                        {
                        }
                    }

                    Pending.Clear();
                }

                return;
            }

            if (Pending.Count == 0)
            {
                return;
            }

            float now = Time.time;
            List<int> finished = null;

            foreach (KeyValuePair<int, PendingCycle> pair in Pending)
            {
                GunScript gun = pair.Value.Gun;
                if (gun == null)
                {
                    if (finished == null)
                    {
                        finished = new List<int>();
                    }

                    finished.Add(pair.Key);
                    continue;
                }

                if (now < pair.Value.At)
                {
                    continue;
                }

                try
                {
                    gun.racked = false;
                    gun.roundInChamber = GunScript.RoundInChamber.Round;
                    gun.firingPinStruck = false;
                }
                catch
                {
                }

                if (finished == null)
                {
                    finished = new List<int>();
                }

                finished.Add(pair.Key);
            }

            if (finished != null)
            {
                for (int i = 0; i < finished.Count; i++)
                {
                    Pending.Remove(finished[i]);
                }
            }
        }
    }

    [HarmonyPatch(typeof(RecipeResult), "SpawnResult")]
    internal static class PatchCraftAlways
    {
        private static int _saved = -1;
        private static float _savedAt;

        private static void Prefix()
        {
            if (!Toggles.CraftAlways)
            {
                return;
            }

            Body body = GameApi.LocalBody;
            if (body == null || body.skills == null)
            {
                return;
            }

            _saved = body.skills.INT;
            _savedAt = Time.unscaledTime;
            if (body.skills.INT < GameApi.MaxSkill)
            {
                body.skills.INT = GameApi.MaxSkill;
            }
        }

        private static void Postfix()
        {
            if (_saved < 0)
            {
                return;
            }

            Body body = GameApi.LocalBody;
            if (body != null && body.skills != null)
            {
                body.skills.INT = _saved;
            }

            _saved = -1;
        }

        internal static void Watchdog()
        {
            if (_saved < 0 || Time.unscaledTime - _savedAt < 1f)
            {
                return;
            }

            Body body = GameApi.LocalBody;
            if (body != null && body.skills != null)
            {
                body.skills.INT = _saved;
            }

            _saved = -1;
        }
    }

    [HarmonyPatch(typeof(Recipe), "GetItemsForRecipe")]
    internal static class PatchNoMaterials
    {
        private static void Postfix(Recipe __instance, ref List<Item> __result)
        {
            if (!Toggles.NoMaterials || __result != null)
            {
                return;
            }

            if (__instance == null || __instance.items == null)
            {
                return;
            }

            List<Item> placeholder = new List<Item>(__instance.items.Count);
            for (int i = 0; i < __instance.items.Count; i++)
            {
                placeholder.Add(null);
            }

            __result = placeholder;
        }
    }

    [HarmonyPatch(typeof(RecipeItem), "UseItem")]
    internal static class PatchConsumeNothing
    {
        private static bool Prefix()
        {
            return !Toggles.NoMaterials;
        }
    }

    [HarmonyPatch(typeof(PlayerCamera), "HandleInput")]
    internal static class PatchHandleInput
    {
        private static bool Prefix()
        {
            return !CheatMenuBehaviour.PanelOpen;
        }
    }

    [HarmonyPatch(typeof(PlayerCamera), "HandleAttacks")]
    internal static class PatchHandleAttacks
    {
        private static bool Prefix()
        {
            return !CheatMenuBehaviour.GameplayClicksBlocked;
        }
    }

    [HarmonyPatch(typeof(PlayerCamera), "HandleDragging")]
    internal static class PatchHandleDragging
    {
        private static bool Prefix()
        {
            return !CheatMenuBehaviour.GameplayClicksBlocked;
        }
    }

    internal sealed class TargetInfo
    {
        public string Name;
        public Body Body;
        public bool Self;
        public bool Remote;
    }

    internal sealed class PendingApply
    {
        public Body Body;
        public Action<Body> Action;
        public Func<Body, bool> Needs;
        public float Until;
        public float Next;
        public bool Remote;
    }

    public partial class CheatMenuBehaviour : MonoBehaviour
    {
        internal enum View
        {
            Main,
            Items,
            Entities,
            Skills,
            States,
            Recipes,
            Filters,
            Liquids,
            LiquidPicker,
            MapEditor,
            AmmoFill,
            Teleport,
            HeldItem,
            Limbs
        }

        internal static CheatMenuBehaviour Instance;
        internal static bool PanelOpen;
        internal static bool GameplayClicksBlocked
        {
            get
            {
                if (PanelOpen)
                {
                    return true;
                }

                CheatMenuBehaviour instance = Instance;
                if (instance == null)
                {
                    return false;
                }

                return instance._destroyMode
                       || !string.IsNullOrEmpty(instance._placeId)
                       || instance._liquidPending != null
                       || instance._mapPlaceBlock >= 0
                       || instance._mapPlaceLiquid >= 0
                       || instance._mapDrain
                       || instance._durabilityMode;
            }
        }

        private bool _open;
        private View _view = View.Main;

        private readonly List<TargetInfo> _targets = new List<TargetInfo>();
        private int _targetIndex;
        private float _targetsAt;

        private float _spawnCondition = 1f;
        private string _itemSearch = string.Empty;
        private string _itemCategory = "全部";
        private int _itemPage;
        private Vector2 _itemScroll;

        private string _entitySearch = string.Empty;
        private string _entityCategory = "全部";
        private int _entityPage;
        private Vector2 _entityScroll;

        private Vector2 _stateScroll;

        private bool _autoMarksman;
        private bool _infiniteAmmo;
        private bool _craftAlways;
        private bool _noMaterials;
        private bool _merchantFriend;
        private bool _infiniteStamina;
        private bool _monsterEsp;
        private bool _trapEsp;
        private bool _lastStand;
        private bool _noRecoil;
        private bool _turretBlind;
        private bool _noJam;

        private string _recipeSearch = string.Empty;
        private int _recipePage;
        private Vector2 _recipeScroll;

        private string _placeId;
        private string _placeName;
        private string _destroyModeName;

        private bool _destroyMode;
        private bool _destroyKeepLoot = true;
        private bool _destroyContinuous = true;
        private float _nextBreakAt;

        private readonly Dictionary<string, PendingApply> _pending = new Dictionary<string, PendingApply>();

        private string _status = string.Empty;
        private bool _statusGood = true;
        private float _statusUntil;

        private float _catalogAt;
        private float _windowX = 40f;
        private float _windowY = 70f;
        private bool _dragging;
        private Vector2 _dragOffset;


        private KeyCode _rackKey = KeyCode.E;
        private KeyCode _unloadKey = KeyCode.G;
        private float _bindAt;

        private readonly List<Canvas> _hiddenCanvases = new List<Canvas>();
        private float _canvasAt;

        private void Awake()
        {
            Instance = this;
            UnityEngine.Object.DontDestroyOnLoad(gameObject);
        }

        private void Start()
        {
            if (Plugin.AutoOpen != null && Plugin.AutoOpen.Value)
            {
                Mp.Refresh();
                if (Mp.CanOpenPanel)
                {
                    _open = true;
                    PanelOpen = true;
                    RefreshTargets(true);
                    if (GameApi.InRun())
                    {
                        HideGameCanvases();
                    }
                }
            }
        }

        /// <summary>游戏 UI 是 UGUI，会画在 IMGUI 之上；打开面板时把它临时藏起来。</summary>
        internal void HideGameCanvases()
        {
            if (Plugin.HideGameUi != null && !Plugin.HideGameUi.Value)
            {
                return;
            }

            if (Time.unscaledTime < _canvasAt)
            {
                return;
            }

            _canvasAt = Time.unscaledTime + 2f;

            try
            {
                Canvas[] canvases = UnityEngine.Object.FindObjectsOfType<Canvas>();
                for (int i = 0; i < canvases.Length; i++)
                {
                    Canvas canvas = canvases[i];
                    if (canvas == null || !canvas.enabled || !canvas.gameObject.activeInHierarchy)
                    {
                        continue;
                    }

                    Transform parent = canvas.transform.parent;
                    if (parent != null && parent.GetComponentInParent<Canvas>() != null)
                    {
                        continue;
                    }

                    _hiddenCanvases.Add(canvas);
                    canvas.enabled = false;
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("隐藏游戏 UI 失败：" + e.Message);
            }
        }

        internal void RestoreCanvases()
        {
            for (int i = 0; i < _hiddenCanvases.Count; i++)
            {
                if (_hiddenCanvases[i] != null)
                {
                    _hiddenCanvases[i].enabled = true;
                }
            }

            _hiddenCanvases.Clear();
        }

        private void LateUpdate()
        {
            PatchTurretBlind.Restore();
        }

        private void Update()
        {
            Mp.Refresh();

            float now = Time.unscaledTime;

            if (now >= _catalogAt)
            {
                _catalogAt = now + 2f;
                if (GameApi.InRun())
                {
                    Catalog.EnsureItems();
                    if (Catalog.Entities.Count == 0)
                    {
                        Catalog.RebuildEntities();
                    }
                }
            }

            HandleToggle();

            if (_open && Input.GetKeyDown(KeyCode.Escape))
            {
                ClosePanel();
                return;
            }

            if (_open)
            {
                RefreshTargets(false);
                if (GameApi.InRun())
                {
                    HideGameCanvases();
                }
                else
                {
                    RestoreCanvases();
                }
            }

            HandlePlacementMode();
            HandleDestroyMode();
            HandleMapAction();
            HandleDurabilityClick();
            Keys.Tick();
            SyncToggles();
            PatchInfiniteAmmo.Tick();
            HandleMarksmanKeys();
            HandleQuickReload();
            HandlePressAmmo();
            HandleTeleportHotkey();
            TickTeleportReinforce();
            MpSync.Tick();
            PatchCraftAlways.Watchdog();
            ApplyPassiveCheats();
            ProcessPending();
        }

        /// <summary>每帧持续生效的开关：商人、体力、背水一战、透视。</summary>
        private void ApplyPassiveCheats()
        {
            Body body = GameApi.LocalBody;

            if (_merchantFriend)
            {
                GameApi.ApplyMerchantFriend();
            }

            if (_infiniteStamina)
            {
                GameApi.LockStamina(body);
            }

            ApplyTemperatureLock();
            ApplyNoRagdoll();

            if (_lastStand)
            {
                GameApi.SetLastStand(body, true);
            }
            else if (GameApi.LastStandActive)
            {
                GameApi.SetLastStand(null, false);
            }

            if (Plugin.EspRange != null)
            {
                Esp.Range = Plugin.EspRange.Value;
            }

            if (Plugin.SkillCap != null && Plugin.SkillCap.Value > 0)
            {
                GameApi.ClampSkills(body, Plugin.SkillCap.Value);
            }
        }

        private void SyncToggles()
        {
            Toggles.InfiniteAmmo = _infiniteAmmo;
            Toggles.CraftAlways = _craftAlways;
            Toggles.NoMaterials = _noMaterials;
            Toggles.AutoMarksman = _autoMarksman;
            Toggles.MerchantFriend = _merchantFriend;
            Toggles.NoRecoil = _noRecoil;
            Toggles.NoRagdoll = _noRagdoll;
            Toggles.TurretBlind = _turretBlind;
            Toggles.NoJam = _noJam;
        }

        /// <summary>让非射手角色也能用「拉栓 / 退弹」快捷键（射手本人由游戏自己处理）。</summary>
        private void HandleMarksmanKeys()
        {
            if (!_autoMarksman || PanelOpen || _destroyMode || !string.IsNullOrEmpty(_placeId))
            {
                return;
            }

            Body body = GameApi.LocalBody;
            PlayerCamera camera = PlayerCamera.main;
            if (body == null || camera == null || body.charType == 1)
            {
                return;
            }

            if (Time.unscaledTime >= _bindAt)
            {
                _bindAt = Time.unscaledTime + 2f;
                try
                {
                    _rackKey = KeyBinds.GetBind("marksmanrack");
                    _unloadKey = KeyBinds.GetBind("marksmanunload");
                }
                catch
                {
                    _rackKey = KeyCode.E;
                    _unloadKey = KeyCode.G;
                }
            }

            try
            {
                if (Input.GetKeyDown(_rackKey))
                {
                    camera.GunRack();
                }

                if (Input.GetKeyDown(_unloadKey))
                {
                    camera.GunEjectMag();
                }
            }
            catch
            {
            }
        }

        private void HandleToggle()
        {
            if (!Input.GetKeyDown(Plugin.ToggleKey.Value))
            {
                return;
            }

            if (!_open)
            {
                _open = true;
                PanelOpen = true;
                RefreshTargets(true);
                HideGameCanvases();
                Cursor.visible = true;
                Cursor.lockState = CursorLockMode.None;

                if (Mp.EspOnly)
                {
                    Plugin.Log.LogInfo("菜单已打开（本机模式：主机未允许客户端作弊，只启用预警/追踪）");
                    Mp.LogPermission();
                }
                else
                {
                    Plugin.Log.LogInfo("菜单已打开");
                }

                return;
            }

            ClosePanel();
        }

        internal void ClosePanel()
        {
            _open = false;
            PanelOpen = false;
            RestoreCanvases();
            Plugin.Log.LogInfo("菜单已关闭");
        }

        internal void RefreshTargets(bool force)
        {
            float now = Time.unscaledTime;
            if (!force && now < _targetsAt)
            {
                return;
            }

            _targetsAt = now + 1f;
            _targets.Clear();

            Body local = GameApi.LocalBody;
            if (local != null)
            {
                _targets.Add(new TargetInfo
                {
                    Name = "我",
                    Body = local,
                    Self = true,
                    Remote = false
                });
            }

            // 客机只能通过主机执行，队友目标对客机没有意义，只保留自己
            if (Mp.InMp && !Mp.IsHost)
            {
                if (_targetIndex >= _targets.Count)
                {
                    _targetIndex = 0;
                }

                return;
            }

            List<PlayerProxy> others = Mp.Others();
            for (int i = 0; i < others.Count; i++)
            {
                PlayerProxy player = others[i];
                if (player == null || player.Body == null)
                {
                    continue;
                }

                string name = "队友 " + (i + 1);
                if (!string.IsNullOrEmpty(player.Name))
                {
                    name = player.Name;
                }

                _targets.Add(new TargetInfo
                {
                    Name = name,
                    Body = player.Body,
                    Self = false,
                    Remote = true
                });
            }

            if (_targetIndex >= _targets.Count)
            {
                _targetIndex = 0;
            }
        }

        internal TargetInfo CurrentTarget
        {
            get
            {
                if (_targetIndex < 0 || _targetIndex >= _targets.Count)
                {
                    return null;
                }

                return _targets[_targetIndex];
            }
        }

        internal void Status(string message, bool good)
        {
            _status = message;
            _statusGood = good;
            _statusUntil = Time.unscaledTime + 4f;
            if (good)
            {
                Plugin.Log.LogInfo(message);
            }
            else
            {
                Plugin.Log.LogWarning(message);
            }
        }

        /// <summary>客机模式：所有服务端权威操作都要转成命令发给主机。</summary>
        internal bool IsClient
        {
            get { return Mp.InMp && !Mp.IsHost; }
        }

        /// <summary>客机时把操作发给主机执行；主机/单机返回 false 表示走本地。</summary>
        internal bool RouteToHost(string command)
        {
            if (!IsClient)
            {
                return false;
            }

            bool ok = Mp.SendAdminCommand(command);
            Status(ok ? "已交给主机执行" : "发送失败：需要房主开启客户端作弊并给你管理员", ok);
            return true;
        }

        /// <summary>
        /// 对当前目标执行一次操作。联机目标会在 3 秒内做「防回写」维持：
        /// 只有数值被对方覆盖时才重新写，结束时再补最后一发，避免两边反复拉扯。
        /// </summary>
        internal void ApplyToTarget(string label, Action<Body> action, string key = null, Func<Body, bool> needs = null)
        {
            TargetInfo target = CurrentTarget;
            if (target == null || target.Body == null)
            {
                Status("还没有进入游戏", false);
                return;
            }

            try
            {
                action(target.Body);
            }
            catch (Exception e)
            {
                Status(label + " 失败：" + e.Message, false);
                return;
            }

            if (target.Remote)
            {
                Mp.PushHealth(target.Body);
                string slot = (key ?? label) + "@" + target.Body.GetInstanceID();
                _pending[slot] = new PendingApply
                {
                    Body = target.Body,
                    Action = action,
                    Needs = needs,
                    Remote = true,
                    // 状态/技能这类会被客户端回写的，维持更久
                    Until = Time.unscaledTime + (key != null ? 10f : 3f),
                    Next = Time.unscaledTime + 0.3f
                };
            }

            Status(label + " → " + target.Name, true);
        }

        private void ProcessPending()
        {
            if (_pending.Count == 0)
            {
                return;
            }

            float now = Time.unscaledTime;
            List<string> finished = null;

            foreach (KeyValuePair<string, PendingApply> pair in _pending)
            {
                PendingApply job = pair.Value;
                bool expired = job.Body == null || now > job.Until;

                if (expired)
                {
                    // 结束时补最后一发，确保最后写入的是我们的值，而不是对方客户端回传的
                    if (job.Body != null && job.Remote)
                    {
                        try
                        {
                            job.Action(job.Body);
                            Mp.PushHealth(job.Body);
                        }
                        catch
                        {
                        }
                    }

                    if (finished == null)
                    {
                        finished = new List<string>();
                    }

                    finished.Add(pair.Key);
                    continue;
                }

                if (now < job.Next)
                {
                    continue;
                }

                job.Next = now + 0.3f;

                try
                {
                    // 只有发生漂移才重写，避免两边数值来回拉扯
                    if (job.Needs == null || job.Needs(job.Body))
                    {
                        job.Action(job.Body);
                        if (job.Remote)
                        {
                            Mp.PushHealth(job.Body);
                        }
                    }
                }
                catch
                {
                    if (finished == null)
                    {
                        finished = new List<string>();
                    }

                    finished.Add(pair.Key);
                }
            }

            if (finished != null)
            {
                for (int i = 0; i < finished.Count; i++)
                {
                    _pending.Remove(finished[i]);
                }
            }
        }

        // ───────────────────────── 放置生物 / 破坏方块 ─────────────────────────

        internal void BeginPlacement(string prefabId, string displayName)
        {
            _placeId = prefabId;
            _placeName = displayName;
            ClosePanel();
            Status("左键放置「" + displayName + "」，右键结束", true);
        }

        private void HandlePlacementMode()
        {
            if (_liquidPending != null)
            {
                if (Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.Escape))
                {
                    _liquidPending = null;
                    Status("已结束放置", true);
                    return;
                }

                if (!Input.GetMouseButtonDown(0))
                {
                    return;
                }

                Vector2 liquidPos = GameApi.MouseWorld();
                bool liquidOk = GameApi.SpawnLiquidContainer(_liquidPending.ContainerId, _liquidPending.Mix, liquidPos);
                if (!liquidOk)
                {
                    Status("生成液体容器失败", false);
                }

                return;
            }

            if (string.IsNullOrEmpty(_placeId))
            {
                return;
            }

            if (Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.Escape))
            {
                _placeId = null;
                _placeName = null;
                Status("已结束放置", true);
                return;
            }

            if (!Input.GetMouseButtonDown(0))
            {
                return;
            }

            Vector2 position = GameApi.MouseWorld();

            if (IsClient)
            {
                RouteToHost("ccm spawn " + _placeId + " " +
                            position.x.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + " " +
                            position.y.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture));
                return;
            }

            bool ok = GameApi.SpawnEntity(position, _placeId);
            if (!ok)
            {
                Status("生成失败：" + _placeId, false);
            }
        }

        internal void BeginDestroyMode(bool keepLoot, bool continuous)
        {
            _destroyMode = true;
            _destroyKeepLoot = keepLoot;
            _destroyContinuous = continuous;
            _destroyModeName = keepLoot ? "挖掘模式（保留掉落）" : "清空模式（无掉落）";
            ClosePanel();
            Status(_destroyModeName + "：左键破坏，右键结束", true);
        }

        private void HandleDestroyMode()
        {
            if (!_destroyMode)
            {
                return;
            }

            if (Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.Escape))
            {
                _destroyMode = false;
                Status("已结束破坏模式", true);
                return;
            }

            bool held = _destroyContinuous ? Input.GetMouseButton(0) : Input.GetMouseButtonDown(0);
            if (!held)
            {
                return;
            }

            float now = Time.unscaledTime;
            if (now < _nextBreakAt)
            {
                return;
            }

            _nextBreakAt = now + 0.08f;
            Vector2 position = GameApi.MouseWorld();
            string result = GameApi.BreakBlock(position, _destroyKeepLoot, !_destroyKeepLoot);
            if (!string.IsNullOrEmpty(result) && result.StartsWith("方块破坏失败", StringComparison.Ordinal))
            {
                Status(result, false);
            }
        }

        internal void ClearModes()
        {
            _placeId = null;
            _placeName = null;
            _destroyMode = false;
        }
    }
}












