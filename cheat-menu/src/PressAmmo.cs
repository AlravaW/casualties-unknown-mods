using System;
using System.Collections.Generic;
using UnityEngine;

namespace CasualtiesCheatMenu
{
    /// <summary>
    /// 压子弹（F9）：拿散装的手枪 / 步枪子弹，往弹匣里压，一次压满一个弹匣。
    ///  · 选弹种：手里拿着手枪/步枪 → 先压它的；否则有步枪弹匣就先步枪，再手枪
    ///  · 选弹匣：优先挑「手上的散弹刚好能压满」的那个（越满越优先），否则挑最空的
    ///  · 压完如果弹匣变重、原来那个容器装不下了 → 换容器 / 塞物品栏 / 掉地上，都会提示
    /// </summary>
    internal static class PressAmmo
    {
        internal const float Cooldown = 0.2f;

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

            List<Loadout.Slot> sources = Loadout.Collect(body, null);

            GunScript held = null;
            try
            {
                Item hand = body.GetItem(body.handSlot);
                held = hand != null ? hand.GetComponent<GunScript>() : null;
            }
            catch
            {
                held = null;
            }

            GunScript.AmmoType type;
            if (!PickType(body, held, sources, out type))
            {
                result.Warn = true;
                result.Message = "身上没有能压的弹匣（需要手枪或步枪弹匣）";
                return result;
            }

            int available = CountRounds(sources, type);
            if (available <= 0)
            {
                result.Warn = true;
                result.Message = "没有散装的" + Loadout.AmmoName(type) + "子弹了";
                return result;
            }

            AmmoScript magazine = PickMagazine(sources, type, available);
            if (magazine == null)
            {
                result.Ok = true;
                result.Message = Loadout.AmmoName(type) + "弹匣都满了";
                return result;
            }

            Item magazineItem = magazine.GetComponent<Item>();
            Container home = null;
            for (int i = 0; i < sources.Count; i++)
            {
                if (sources[i].Item == magazineItem)
                {
                    home = sources[i].Parent;
                    break;
                }
            }

            int need = Mathf.Max(0, magazine.maxRounds - magazine.rounds);
            int pressed = 0;
            int room = need;

            for (int i = 0; i < sources.Count && pressed < room; i++)
            {
                Item item = sources[i].Item;
                if (item == null || item == magazineItem)
                {
                    continue;
                }

                AmmoScript round = item.GetComponent<AmmoScript>();
                if (round == null || round.itemType != AmmoScript.AmmoItemType.Round || round.ammoType != type)
                {
                    continue;
                }

                int before = magazine.rounds;
                try
                {
                    if (magazine.rounds >= magazine.maxRounds)
                    {
                        break;
                    }

                    // 直接加弹数 + 销毁这颗散弹：不走 LoadRound，避免一次压 30 发叠 30 条上弹音效
                    magazine.rounds++;
                    UnityEngine.Object.Destroy(item.gameObject);
                }
                catch
                {
                    break;
                }

                if (magazine.rounds > before)
                {
                    pressed++;
                }
            }

            if (pressed <= 0)
            {
                result.Warn = true;
                result.Message = "压弹失败";
                return result;
            }

            try
            {
                Sound.Play("gunloadshell", magazineItem.transform.position);
            }
            catch
            {
            }

            // 压完弹匣变重了：原来那个容器可能装不下 → 换地方
            bool moved = false;
            bool dropped = false;
            if (Loadout.ContainerTooHeavy(home, magazineItem))
            {
                try
                {
                    home.UnloadItem(magazineItem, body);
                }
                catch
                {
                }

                moved = true;
                dropped = !Loadout.TryPlace(body, magazineItem, null, sources);
            }

            result.Ok = true;
            result.Message = Loadout.AmmoName(type) + "弹匣 " + magazine.rounds + "/" + magazine.maxRounds
                             + "（压入 " + pressed + " 发）";

            if (moved && !dropped)
            {
                result.Message += "，弹匣变重换了容器";
            }
            else if (dropped)
            {
                result.Warn = true;
                result.Message += "，弹匣太重没地方放，掉在地上了";
            }

            // 手上这发要是刚好压满，顺手提示一句还剩多少散弹
            int left = available - pressed;
            if (left > 0)
            {
                result.Message += "，还剩 " + left + " 发散弹";
            }

            return result;
        }

        /// <summary>选弹种：手上枪的优先，其次步枪，再次手枪。</summary>
        private static bool PickType(Body body, GunScript held, List<Loadout.Slot> sources, out GunScript.AmmoType type)
        {
            type = GunScript.AmmoType.Rifle;

            if (held != null && HasMagazine(sources, held.ammoType))
            {
                type = held.ammoType;
                return true;
            }

            if (HasMagazine(sources, GunScript.AmmoType.Rifle))
            {
                type = GunScript.AmmoType.Rifle;
                return true;
            }

            if (HasMagazine(sources, GunScript.AmmoType.Pistol))
            {
                type = GunScript.AmmoType.Pistol;
                return true;
            }

            return false;
        }

        private static bool HasMagazine(List<Loadout.Slot> sources, GunScript.AmmoType type)
        {
            if (!HasMagazineItem(type))
            {
                return false;
            }

            for (int i = 0; i < sources.Count; i++)
            {
                AmmoScript ammo = sources[i].Item != null ? sources[i].Item.GetComponent<AmmoScript>() : null;
                if (ammo != null && ammo.itemType == AmmoScript.AmmoItemType.Magazine && ammo.ammoType == type)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool HasMagazineItem(GunScript.AmmoType type)
        {
            string id = Loadout.MagazineId(type);
            return !string.IsNullOrEmpty(id) && id != "geofruit";
        }

        private static int CountRounds(List<Loadout.Slot> sources, GunScript.AmmoType type)
        {
            int count = 0;
            for (int i = 0; i < sources.Count; i++)
            {
                Item item = sources[i].Item;
                if (item == null)
                {
                    continue;
                }

                AmmoScript ammo = item.GetComponent<AmmoScript>();
                if (ammo != null && ammo.itemType == AmmoScript.AmmoItemType.Round && ammo.ammoType == type)
                {
                    count++;
                }
            }

            return count;
        }

        /// <summary>
        /// 挑要压的弹匣：
        ///  ① 先挑「手上的散弹够压满」的里最满的那个（一按就满，手感最好）
        ///  ② 没有就挑最空的（能压进去最多的）
        /// </summary>
        private static AmmoScript PickMagazine(List<Loadout.Slot> sources, GunScript.AmmoType type, int available)
        {
            AmmoScript completable = null;
            AmmoScript emptiest = null;
            int emptiestRounds = int.MaxValue;

            for (int i = 0; i < sources.Count; i++)
            {
                Item item = sources[i].Item;
                if (item == null)
                {
                    continue;
                }

                AmmoScript ammo = item.GetComponent<AmmoScript>();
                if (ammo == null || ammo.itemType != AmmoScript.AmmoItemType.Magazine || ammo.ammoType != type)
                {
                    continue;
                }

                int missing = ammo.maxRounds - ammo.rounds;
                if (missing <= 0)
                {
                    continue;
                }

                if (missing <= available && (completable == null || ammo.rounds > completable.rounds))
                {
                    completable = ammo;
                }

                if (ammo.rounds < emptiestRounds)
                {
                    emptiestRounds = ammo.rounds;
                    emptiest = ammo;
                }
            }

            return completable != null ? completable : emptiest;
        }
    }

    public partial class CheatMenuBehaviour
    {
        private bool _pressAmmo;
        private float _pressAmmoReadyAt;

        /// <summary>压子弹键：一次压满一个弹匣；弹匣变重放不下会自动换容器/掉地上。</summary>
        private void HandlePressAmmo()
        {
            if (!_pressAmmo || PanelOpen || GameplayClicksBlocked)
            {
                return;
            }

            if (Time.unscaledTime < _pressAmmoReadyAt)
            {
                return;
            }

            KeyCode key = Plugin.PressAmmoKey != null ? Plugin.PressAmmoKey.Value : KeyCode.F9;
            if (key == KeyCode.None || !Input.GetKeyDown(key))
            {
                return;
            }

            if (!GameApi.InRun())
            {
                return;
            }

            _pressAmmoReadyAt = Time.unscaledTime + PressAmmo.Cooldown;

            PressAmmo.Outcome outcome;
            try
            {
                outcome = PressAmmo.Perform(GameApi.LocalBody);
            }
            catch (Exception e)
            {
                outcome = new PressAmmo.Outcome { Message = "压弹出错：" + e.Message, Warn = true };
            }

            if (string.IsNullOrEmpty(outcome.Message))
            {
                return;
            }

            Status(outcome.Message, outcome.Ok && !outcome.Warn);
            Alert(outcome.Message, outcome.Warn);
        }
    }
}
