using System;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesMarksmanKeys
{
    /// <summary>
    /// 让非射手角色也能用「拉栓 / 退弹」快捷键，并显示枪械 HUD 里的弹药数。
    /// 纯客户端，不需要房主安装。只改按键与 HUD 显示，不改任何数值。
    /// </summary>
    [BepInPlugin(Guid, Name, Version)]
    public class MarksmanKeysPlugin : BaseUnityPlugin
    {
        public const string Guid = "cu.marksmankeys";
        public const string Name = "未知伤亡 · 通用拉栓";
        public const string Version = "1.1.0";

        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> EnableUnload;
        internal static ConfigEntry<bool> EnableRack;
        internal static ConfigEntry<bool> ShowAmmo;

        private void Awake()
        {
            Log = Logger;

            EnableRack = Config.Bind("General", "EnableRack", true, "允许非射手角色按拉栓键（默认 E）");
            EnableUnload = Config.Bind("General", "EnableUnload", true, "允许非射手角色按退弹键（默认 G）");
            ShowAmmo = Config.Bind("General", "ShowAmmo", true, "非射手角色也显示枪械 HUD 的弹药数/按键提示");

            try
            {
                Harmony harmony = new Harmony(Guid);
                harmony.PatchAll(typeof(PatchGunHud));
                Log.LogInfo("枪械 HUD 补丁已应用");
            }
            catch (Exception e)
            {
                Log.LogError("枪械 HUD 补丁失败：" + e);
            }

            GameObject host = new GameObject("CasualtiesMarksmanKeysHost");
            UnityEngine.Object.DontDestroyOnLoad(host);
            host.hideFlags = HideFlags.HideAndDontSave;
            host.AddComponent<MarksmanKeysBehaviour>();

            Log.LogInfo("通用拉栓已加载：非射手角色可用拉栓键、可见弹药数（射手本人不受影响）");
        }
    }

    [HarmonyPatch(typeof(PlayerCamera), "HandleGunMenu")]
    internal static class PatchGunHud
    {
        private static void Postfix(PlayerCamera __instance)
        {
            if (!MarksmanKeysPlugin.ShowAmmo.Value || __instance == null || __instance.body == null)
            {
                return;
            }

            // 射手原版就显示，不用管
            if (__instance.body.charType == 1)
            {
                return;
            }

            TMPro.TextMeshProUGUI[] texts = __instance.gunBindText;
            if (texts == null)
            {
                return;
            }

            for (int i = 0; i < texts.Length; i++)
            {
                if (texts[i] != null)
                {
                    texts[i].enabled = true;
                }
            }
        }
    }

    public class MarksmanKeysBehaviour : MonoBehaviour
    {
        private KeyCode _rackKey = KeyCode.E;
        private KeyCode _unloadKey = KeyCode.G;
        private float _bindAt;

        private static Type _cheatType;
        private static float _cheatProbeAt;

        private void Update()
        {
            PlayerCamera camera = PlayerCamera.main;
            if (camera == null || camera.body == null)
            {
                return;
            }

            // 射手本人由游戏原生处理，这里完全让开，避免同一按键触发两次
            if (camera.body.charType == 1)
            {
                return;
            }

            // 输入框 / 面板打开时不响应，避免在聊天或搜索里按 E 就拉栓
            if (GUIUtility.keyboardControl != 0)
            {
                return;
            }

            if (CheatModHandlesIt())
            {
                return;
            }

            RefreshBinds();

            try
            {
                if (MarksmanKeysPlugin.EnableRack.Value && Input.GetKeyDown(_rackKey))
                {
                    camera.GunRack();
                }

                if (MarksmanKeysPlugin.EnableUnload.Value && Input.GetKeyDown(_unloadKey))
                {
                    camera.GunEjectMag();
                }
            }
            catch
            {
            }
        }

        private void RefreshBinds()
        {
            if (Time.unscaledTime < _bindAt)
            {
                return;
            }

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

        /// <summary>
        /// 如果作弊菜单也在跑，并且它开着「枪械快捷键」或者面板正开着，就交给它处理，
        /// 避免同一次按键被两个插件各触发一次（拉栓是切换，触发两次等于没拉）。
        /// </summary>
        private static bool CheatModHandlesIt()
        {
            if (_cheatType == null)
            {
                ProbeCheatType();
                if (_cheatType == null)
                {
                    return false;
                }
            }

            try
            {
                FieldInfo panelOpen = _cheatType.GetField("PanelOpen",
                    BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                if (panelOpen != null && (bool)panelOpen.GetValue(null))
                {
                    return true;
                }

                FieldInfo instanceField = _cheatType.GetField("Instance",
                    BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                object instance = instanceField != null ? instanceField.GetValue(null) : null;
                if (instance == null)
                {
                    return false;
                }

                FieldInfo toggle = _cheatType.GetField("_autoMarksman",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                return toggle != null && (bool)toggle.GetValue(instance);
            }
            catch
            {
                return false;
            }
        }

        private static void ProbeCheatType()
        {
            if (Time.unscaledTime < _cheatProbeAt)
            {
                return;
            }

            _cheatProbeAt = Time.unscaledTime + 5f;

            try
            {
                Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < assemblies.Length; i++)
                {
                    if (assemblies[i].GetName().Name == "CasualtiesCheatMenu")
                    {
                        _cheatType = assemblies[i].GetType("CasualtiesCheatMenu.CheatMenuBehaviour");
                        break;
                    }
                }
            }
            catch
            {
            }
        }
    }
}
