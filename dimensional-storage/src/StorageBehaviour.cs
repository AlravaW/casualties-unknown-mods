using BepInEx;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesStorage
{
    /// <summary>把游戏里的常用对象包一层，省得到处写 PlayerCamera.main.xxx。</summary>
    internal static class GameApi
    {
        internal static Body LocalBody
        {
            get
            {
                PlayerCamera camera = PlayerCamera.main;
                return camera != null ? camera.body : null;
            }
        }

        internal static bool InRun()
        {
            return LocalBody != null && WorldGeneration.world != null;
        }
    }

    /// <summary>
    /// 只改一处：次元仓库自己的 LoadItem 不走游戏原来那套限制
    /// （原版遇到「容器里还有东西的物品」只弹个警告就不收了，也看重量上限）。
    /// </summary>
    [HarmonyPatch(typeof(Container), "LoadItem")]
    internal static class StoragePatches
    {
        private static bool Prefix(Container __instance, Item item)
        {
            if (!StorageContainer.IsStorage(__instance))
            {
                return true;
            }

            StorageContainer.Attach(__instance, item);

            try
            {
                PlayerCamera camera = PlayerCamera.main;
                if (camera != null && camera.currentContainer == __instance)
                {
                    camera.RepopulateContainer();
                }
            }
            catch
            {
            }

            return false;
        }
    }

    /// <summary>按键、跟随、定期写盘。</summary>
    public class StorageBehaviour : MonoBehaviour
    {
        private void Update()
        {
            if (Input.GetKeyDown(Plugin.Hotkey.Value))
            {
                if (GameApi.InRun())
                {
                    StorageContainer.Toggle();
                }
            }

            StorageContainer.FollowPlayer();
            StoragePersistence.Tick();
        }

        private void OnApplicationQuit()
        {
            StoragePersistence.Save(true);
        }

        private void OnDestroy()
        {
            StoragePersistence.Save(true);
        }
    }
}
