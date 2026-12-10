using System;
using System.Collections.Generic;
using UnityEngine;

namespace CasualtiesCheatMenu
{
    /// <summary>
    /// 快捷换弹（F7）：
    ///  · 直装枪（霰弹/栓动，feedType=Direct）→ 从弹带、容器、背包里掏单发子弹塞进枪里
    ///  · 弹匣枪（Mag）→ 挑子弹最多的弹匣换上去，换下来的旧弹匣尽量塞回原位，放不下就找别的容器，
    ///    实在没地方就掉在地上并给提示
    /// </summary>
    internal static class QuickReload
    {
        internal const float Cooldown = 0.3f;

        internal struct Outcome
        {
            public bool Ok;
            public bool Warn;
            public string Message;
        }

        internal static Outcome Perform(Body body)
        {
            Outcome result = new Outcome { Ok = false, Warn = false, Message = string.Empty };

            if (body == null)
            {
                result.Message = "还没有进入游戏";
                return result;
            }

            Item gunItem;
            GunScript gun;
            try
            {
                gunItem = body.GetItem(body.handSlot);
                gun = gunItem != null ? gunItem.GetComponent<GunScript>() : null;
            }
            catch
            {
                gunItem = null;
                gun = null;
            }

            if (gun == null)
            {
                result.Message = "手里没有枪";
                result.Warn = true;
                return result;
            }

            List<Loadout.Slot> sources = Loadout.Collect(body, gunItem);

            try
            {
                if (gun.feedType == GunScript.FeedType.Direct)
                {
                    return ReloadDirect(gun, sources);
                }

                // 弹匣类枪；霰弹没有对应弹匣物品，退回直装逻辑
                string magId = Loadout.MagazineId(gun.ammoType);
                if (string.IsNullOrEmpty(magId) || magId == "geofruit")
                {
                    return ReloadDirect(gun, sources);
                }

                return ReloadMagazine(body, gun, sources);
            }
            catch (Exception e)
            {
                result.Message = "换弹出错：" + e.Message;
                result.Warn = true;
                return result;
            }
        }

        // ───────────────────────── 直装（霰弹 / 栓动） ─────────────────────────

        private static Outcome ReloadDirect(GunScript gun, List<Loadout.Slot> sources)
        {
            Outcome result = new Outcome();
            int loaded = 0;

            if (Full(gun))
            {
                result.Message = "枪已经装满了（" + gun.roundsInMag + "/" + gun.magCapacity + "）";
                result.Ok = true;
                return result;
            }

            for (int i = 0; i < sources.Count && !Full(gun); i++)
            {
                Item item = sources[i].Item;
                if (item == null)
                {
                    continue;
                }

                AmmoScript ammo = item.GetComponent<AmmoScript>();
                if (ammo == null || ammo.itemType != AmmoScript.AmmoItemType.Round || ammo.ammoType != gun.ammoType)
                {
                    continue;
                }

                int before = Count(gun);
                try
                {
                    gun.LoadMag(ammo);
                }
                catch
                {
                    break;
                }

                if (Count(gun) > before)
                {
                    loaded++;
                }
            }

            if (loaded > 0)
            {
                result.Ok = true;
                result.Message = "装填 +" + loaded + " 发（" + gun.roundsInMag + "/" + gun.magCapacity + "）";
                return result;
            }

            if (Full(gun))
            {
                result.Message = "枪已经装满了（" + gun.roundsInMag + "/" + gun.magCapacity + "）";
                result.Ok = true;
                return result;
            }

            result.Warn = true;
            result.Message = "没有找到可用的" + Loadout.AmmoName(gun.ammoType) + "子弹";
            return result;
        }

        // ───────────────────────── 弹匣（手枪 / 步枪） ─────────────────────────

        private static Outcome ReloadMagazine(Body body, GunScript gun, List<Loadout.Slot> sources)
        {
            Outcome result = new Outcome();

            Loadout.Slot bestSource = null;
            AmmoScript best = null;

            for (int i = 0; i < sources.Count; i++)
            {
                Item item = sources[i].Item;
                if (item == null)
                {
                    continue;
                }

                AmmoScript ammo = item.GetComponent<AmmoScript>();
                if (ammo == null || ammo.itemType != AmmoScript.AmmoItemType.Magazine || ammo.ammoType != gun.ammoType)
                {
                    continue;
                }

                // 子弹数优先，数量相同则按取用优先级（弹带在前）
                if (best == null || ammo.rounds > best.rounds
                    || (ammo.rounds == best.rounds && sources[i].Priority < bestSource.Priority))
                {
                    best = ammo;
                    bestSource = sources[i];
                }
            }

            if (best == null)
            {
                result.Warn = true;
                result.Message = "身上没有" + Loadout.AmmoName(gun.ammoType) + "弹匣了";
                return result;
            }

            if (best.rounds <= 0)
            {
                result.Warn = true;
                result.Message = "身上的" + Loadout.AmmoName(gun.ammoType) + "弹匣都是空的";
                return result;
            }

            if (gun.hasMag && best.rounds <= gun.roundsInMag)
            {
                result.Ok = true;
                result.Message = "没有更满的弹匣了（当前 " + gun.roundsInMag + " 发）";
                return result;
            }

            int oldRounds = Mathf.Max(0, gun.roundsInMag);
            bool hadMag = gun.hasMag;
            Container home = bestSource.Parent;

            // 1) 把新弹匣从原容器里取出来
            if (home != null)
            {
                try
                {
                    home.UnloadItem(bestSource.Item, body);
                }
                catch
                {
                }
            }

            // 2) 插进枪里（LoadMag 要求 hasMag=false 才会吃弹匣）
            gun.hasMag = false;
            try
            {
                gun.LoadMag(best);
            }
            catch
            {
                Loadout.TryPlace(body, bestSource.Item, home, sources);
                result.Warn = true;
                result.Message = "换弹失败";
                return result;
            }

            if (!gun.hasMag)
            {
                Loadout.TryPlace(body, bestSource.Item, home, sources);
                result.Warn = true;
                result.Message = "换弹失败";
                return result;
            }

            // 3) 旧弹匣变成物品，尽量塞回新弹匣原来的位置
            bool dropped = false;
            if (hadMag)
            {
                Item oldMag = Loadout.MakeMagazine(Loadout.MagazineId(gun.ammoType), gun.transform.position, oldRounds);
                if (oldMag != null && !Loadout.TryPlace(body, oldMag, home, sources))
                {
                    dropped = true;
                }
            }

            result.Ok = true;
            result.Message = "换弹匣：" + oldRounds + " → " + gun.roundsInMag + " 发";
            if (dropped)
            {
                result.Warn = true;
                result.Message += "，旧弹匣没地方放，掉在地上了（" + oldRounds + " 发）";
            }

            return result;
        }

        private static bool Full(GunScript gun)
        {
            if (gun.roundsInMag < gun.magCapacity)
            {
                return false;
            }

            // 管满了还能往膛里压一发
            if (gun.racked && gun.roundInChamber == GunScript.RoundInChamber.None)
            {
                return false;
            }

            return true;
        }

        private static int Count(GunScript gun)
        {
            return Mathf.Max(0, gun.roundsInMag)
                   + (gun.roundInChamber != GunScript.RoundInChamber.None ? 1 : 0);
        }
    }

    public partial class CheatMenuBehaviour
    {
        private bool _quickReload;
        private float _reloadReadyAt;

        /// <summary>快捷换弹键：手里是弹匣枪就换弹匣，直装枪就塞单发。0.3 秒冷却，连点无效。</summary>
        private void HandleQuickReload()
        {
            if (!_quickReload || PanelOpen || GameplayClicksBlocked)
            {
                return;
            }

            if (Time.unscaledTime < _reloadReadyAt)
            {
                return;
            }

            KeyCode key = Plugin.QuickReloadKey != null ? Plugin.QuickReloadKey.Value : KeyCode.F7;
            if (key == KeyCode.None || !Input.GetKeyDown(key))
            {
                return;
            }

            if (!GameApi.InRun())
            {
                return;
            }

            _reloadReadyAt = Time.unscaledTime + QuickReload.Cooldown;

            QuickReload.Outcome outcome;
            try
            {
                outcome = QuickReload.Perform(GameApi.LocalBody);
            }
            catch (Exception e)
            {
                outcome = new QuickReload.Outcome { Message = "换弹出错：" + e.Message, Warn = true };
            }

            if (string.IsNullOrEmpty(outcome.Message))
            {
                return;
            }

            Status(outcome.Message, outcome.Ok && !outcome.Warn);
            Alert(outcome.Message, outcome.Warn);
        }

        /// <summary>用游戏自己的提示条弹一句，不用开面板也能看见。</summary>
        private static void Alert(string message, bool warn)
        {
            try
            {
                PlayerCamera camera = PlayerCamera.main;
                if (camera != null)
                {
                    camera.DoAlert(message, warn);
                }
            }
            catch
            {
            }
        }
    }
}
