using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesStorage
{
    [BepInPlugin(Guid, Name, Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "cu.storage";
        public const string Name = "未知伤亡 · 次元仓库";
        public const string Version = "1.0.1";

        internal static ManualLogSource Log;
        internal static ConfigEntry<KeyCode> Hotkey;
        internal static ConfigEntry<bool> AutoOpenInventory;

        private void Awake()
        {
            Log = Logger;
            Hotkey = Config.Bind("General", "Hotkey", KeyCode.F10,
                "打开 / 关闭次元仓库的按键（不能和游戏键位冲突；F12 是 Steam 截图别用）");
            AutoOpenInventory = Config.Bind("General", "AutoOpenInventory", true,
                "打开仓库时顺带把游戏自带的背包轮盘也打开（不然只有仓库面板，不方便拖东西）");

            try
            {
                Harmony harmony = new Harmony(Guid);
                harmony.PatchAll(typeof(StoragePatches));
                Log.LogInfo("补丁已应用：Container.LoadItem");
            }
            catch (Exception e)
            {
                Log.LogError("Harmony 初始化失败：" + e);
            }

            GameObject host = new GameObject("CasualtiesStorageHost");
            UnityEngine.Object.DontDestroyOnLoad(host);
            host.hideFlags = HideFlags.HideAndDontSave;
            host.AddComponent<StorageBehaviour>();

            Log.LogInfo("次元仓库已加载，按键 " + Hotkey.Value);
        }
    }
}
