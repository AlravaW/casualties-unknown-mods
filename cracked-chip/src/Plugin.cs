using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesCrackedChip
{
    /// <summary>
    /// 自制破解芯片：无芯片开局时，让医疗面板和状态提示按「有芯片」的方式显示，
    /// 但只在 UI 更新期间临时切换，不会改变局内真实的无芯片状态，因此不影响反抗结局。
    /// </summary>
    [BepInPlugin(Guid, Name, Version)]
    public class CrackedChipPlugin : BaseUnityPlugin
    {
        public const string Guid = "cu.crackedchip";
        public const string Name = "未知伤亡 · 自制破解芯片";
        public const string Version = "1.2.0";

        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> PatchMoodles;
        internal static ConfigEntry<bool> PatchUi;
        internal static ConfigEntry<bool> SeeThroughWalls;
        internal static ConfigEntry<bool> ChipFeatures;

        private void Awake()
        {
            Log = Logger;

            PatchUi = Config.Bind("General", "ShowChipUi", true, "无芯片模式下显示被隐藏的医疗面板内容");
            PatchMoodles = Config.Bind("General", "ShowChipMoodles", true, "无芯片模式下显示芯片专属状态（心跳等）");
            SeeThroughWalls = Config.Bind("General", "SeeThroughWalls", true, "无芯片模式下取消视野遮罩（可看穿方块，类似有芯片）");
            ChipFeatures = Config.Bind("General", "FullChipExperience", true,
                "无芯片模式下补齐其余芯片专属表现（枪膛图标、脱臼读数、辐射心跳音等）");

            try
            {
                Harmony harmony = new Harmony(Guid);
                harmony.PatchAll(typeof(PatchSetUnchippedUI));
                harmony.PatchAll(typeof(PatchMoodleUpdate));
                harmony.PatchAll(typeof(PatchLineOfSight));
                harmony.PatchAll(typeof(PatchMusicUpdate));
                harmony.PatchAll(typeof(PatchGunHud));
                harmony.PatchAll(typeof(PatchDislocationUi));
                Log.LogInfo("补丁已应用");
            }
            catch (Exception e)
            {
                Log.LogError("补丁失败：" + e);
            }

            GameObject host = new GameObject("CrackedChipHost");
            UnityEngine.Object.DontDestroyOnLoad(host);
            host.hideFlags = HideFlags.HideAndDontSave;
            host.AddComponent<CrackedChipBehaviour>();

            Log.LogInfo("自制破解芯片已加载（仅无芯片模式生效，不影响结局判定）");
        }
    }

    [HarmonyPatch(typeof(PlayerCamera), "SetUnchippedUI")]
    internal static class PatchSetUnchippedUI
    {
        private static void Postfix()
        {
            if (!CrackedChipPlugin.PatchUi.Value)
            {
                return;
            }

            ChipRuntime.EnableChipUi();
        }
    }

    [HarmonyPatch(typeof(MoodleManager), "UpdateMoodles")]
    internal static class PatchMoodleUpdate
    {
        private static void Prefix()
        {
            if (!CrackedChipPlugin.PatchMoodles.Value)
            {
                return;
            }

            ChipRuntime.BeginForcedChipped();
        }

        private static void Postfix()
        {
            ChipRuntime.EndForcedChipped();
        }
    }

    [HarmonyPatch(typeof(WorldGeneration), "get_lineOfSightEnabled")]    internal static class PatchLineOfSight
    {
        private static bool Prefix(ref bool __result)
        {
            if (!CrackedChipPlugin.SeeThroughWalls.Value)
            {
                return true;
            }

            WorldGeneration world = WorldGeneration.world;
            if (world == null || !world.unchippedMode)
            {
                return true;
            }

            // 无芯片时才关掉视野遮罩；有芯片或正常局保持原样
            __result = false;
            return false;
        }
    }

    [HarmonyPatch(typeof(MusicManager), "Update")]
    internal static class PatchMusicUpdate
    {
        private static void Prefix()
        {
            if (CrackedChipPlugin.ChipFeatures.Value)
            {
                ChipRuntime.BeginForcedChipped();
            }
        }

        private static void Postfix()
        {
            ChipRuntime.EndForcedChipped();
        }
    }

    [HarmonyPatch(typeof(PlayerCamera), "HandleGunMenu")]
    internal static class PatchGunHud
    {
        private static void Postfix(PlayerCamera __instance)
        {
            if (!CrackedChipPlugin.ChipFeatures.Value || __instance == null)
            {
                return;
            }

            WorldGeneration world = WorldGeneration.world;
            if (world == null || !world.unchippedMode)
            {
                return;
            }

            try
            {
                Body body = __instance.body;
                if (body == null || !body.HoldingItem(body.handSlot))
                {
                    return;
                }

                Item item = body.GetItem(body.handSlot);
                if (item == null || item.Stats == null || !item.Stats.HasTag("gun"))
                {
                    return;
                }

                GunScript gun = item.GetComponent<GunScript>();
                if (gun == null || __instance.gunBulletImage == null || __instance.gunBulletSprites == null)
                {
                    return;
                }

                int index = (int)gun.roundInChamber;
                if (index >= 0 && index < __instance.gunBulletSprites.Length)
                {
                    __instance.gunBulletImage.sprite = __instance.gunBulletSprites[index];
                }
            }
            catch
            {
            }
        }
    }

    [HarmonyPatch(typeof(DislocationMinigame), "Update")]
    internal static class PatchDislocationUi
    {
        private static readonly System.Reflection.FieldInfo TextField =
            AccessTools.Field(typeof(DislocationMinigame), "remainingText");

        private static void Postfix(DislocationMinigame __instance)
        {
            if (!CrackedChipPlugin.ChipFeatures.Value || __instance == null)
            {
                return;
            }

            WorldGeneration world = WorldGeneration.world;
            if (world == null || !world.unchippedMode || TextField == null)
            {
                return;
            }

            try
            {
                TMPro.TextMeshProUGUI text = TextField.GetValue(__instance) as TMPro.TextMeshProUGUI;
                if (text != null && !text.enabled)
                {
                    text.enabled = true;
                }
            }
            catch
            {
            }
        }
    }

    public class CrackedChipBehaviour : MonoBehaviour
    {
        private float _nextUiAt;
        private float _nextMaskAt;

        private void Update()
        {
            ChipRuntime.Watchdog();

            if (CrackedChipPlugin.SeeThroughWalls.Value && Time.unscaledTime >= _nextMaskAt)
            {
                _nextMaskAt = Time.unscaledTime + 1f;
                ChipRuntime.ClearVisionMask();
            }

            if (!CrackedChipPlugin.PatchUi.Value || Time.unscaledTime < _nextUiAt)
            {
                return;
            }

            _nextUiAt = Time.unscaledTime + 2f;
            ChipRuntime.EnableChipUi();
        }
    }

    /// <summary>无芯片模式下的「假装有芯片」运行时。</summary>
    internal static class ChipRuntime
    {
        private static int _depth;
        private static float _deadline;

        /// <summary>UI 更新期间临时把世界标成「有芯片」，让专属提示照常生成。</summary>
        internal static void BeginForcedChipped()
        {
            WorldGeneration world = WorldGeneration.world;
            if (world == null || !world.unchippedMode)
            {
                return;
            }

            if (_depth == 0)
            {
                _deadline = Time.unscaledTime + 0.5f;
            }

            _depth++;
            world.unchippedMode = false;
        }

        internal static void EndForcedChipped()
        {
            if (_depth <= 0)
            {
                return;
            }

            _depth--;
            if (_depth == 0)
            {
                Restore();
            }
        }

        /// <summary>异常保护：如果补丁中途没恢复，超时强制还原，绝不把无芯片局改成有芯片局。</summary>
        internal static void Watchdog()
        {
            if (_depth > 0 && Time.unscaledTime > _deadline)
            {
                Restore();
            }
        }

        private static void Restore()
        {
            _depth = 0;
            WorldGeneration world = WorldGeneration.world;
            if (world != null)
            {
                world.unchippedMode = true;
            }
        }

        /// <summary>清掉视野遮罩（方块黑影），让无芯片模式也能看穿地形。</summary>
        internal static void ClearVisionMask()
        {
            WorldGeneration world = WorldGeneration.world;
            if (world == null || !world.unchippedMode)
            {
                return;
            }

            try
            {
                PlayerCamera camera = PlayerCamera.main;
                if (camera == null || camera.LOSHole == null)
                {
                    return;
                }

                VisionMask mask = camera.LOSHole.GetComponent<VisionMask>();
                if (mask != null)
                {
                    mask.ClearMask();
                }
            }
            catch (Exception e)
            {
                CrackedChipPlugin.Log.LogWarning("清除视野遮罩失败：" + e.Message);
            }
        }

        /// <summary>把无芯片时被隐藏的医疗面板元素重新打开。</summary>
        internal static void EnableChipUi()        {
            WorldGeneration world = WorldGeneration.world;
            if (world == null || !world.unchippedMode)
            {
                return;
            }

            try
            {
                WoundView view = WoundView.view;
                if (view != null && view.disableWhenUnchipped != null)
                {
                    for (int i = 0; i < view.disableWhenUnchipped.Count; i++)
                    {
                        GameObject go = view.disableWhenUnchipped[i];
                        if (go != null && !go.activeSelf)
                        {
                            go.SetActive(true);
                        }
                    }
                }

                PlayerCamera camera = PlayerCamera.main;
                if (camera != null && camera.depthMeter != null && !camera.depthMeter.activeSelf)
                {
                    camera.depthMeter.SetActive(true);
                }
            }
            catch (Exception e)
            {
                CrackedChipPlugin.Log.LogWarning("显示芯片 UI 失败：" + e.Message);
            }
        }
    }
}

