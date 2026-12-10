using System.Collections.Generic;
using UnityEngine;

namespace CasualtiesCheatMenu
{
    public partial class CheatMenuBehaviour
    {
        private int _tpFrom;
        private int _tpDest;
        private int _tpSelfDest;
        private bool _tpHotkey;
        private float _tpReadyAt;

        private struct PendingTeleport
        {
            public Body Body;
            public Vector2 Position;
            public int Left;
            public float NextAt;
        }

        private readonly List<PendingTeleport> _tpQueue = new List<PendingTeleport>();

        private const float TeleportCooldown = 0.25f;

        private void DrawTeleportView()
        {
            DrawBackRow("传送");

            Body me = GameApi.LocalBody;
            if (me == null)
            {
                GUILayout.Label("还没有进入游戏。", Ui.Small);
                return;
            }

            RefreshTargets(false);

            int targetCount = _targets.Count;
            int destCount = targetCount + 1; // 玩家列表 + 鼠标位置
            if (targetCount == 0)
            {
                GUILayout.Label("没有可传送的对象。", Ui.Small);
                return;
            }

            _tpFrom = Mathf.Clamp(_tpFrom, 0, targetCount - 1);
            _tpDest = Mathf.Clamp(_tpDest, 0, destCount - 1);
            _tpSelfDest = Mathf.Clamp(_tpSelfDest, 0, destCount - 1);

            // ── 模块 1：把某人传送到某处 ──
            GUILayout.BeginVertical(Ui.Card);
            GUILayout.Label("传送玩家", Ui.Label);
            GUILayout.BeginHorizontal();
            GUILayout.Label("将", Ui.Label, GUILayout.Width(22f));
            _tpFrom = DrawCycle(_tpFrom, targetCount, TargetName(_tpFrom), 160f);
            GUILayout.Label("传送至", Ui.Label, GUILayout.Width(48f));
            _tpDest = DrawCycle(_tpDest, destCount, DestName(_tpDest), 160f);
            if (GUILayout.Button("传送", Ui.ButtonPrimary, GUILayout.Width(62f), GUILayout.Height(28f)))
            {
                TeleportFromTo(_tpFrom, _tpDest);
            }

            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.Label(TargetSummary(targetCount, destCount, "被传送者"), Ui.Small);
            GUILayout.EndVertical();

            GUILayout.Space(4f);

            // ── 模块 2：我自己传送至 ──
            GUILayout.BeginVertical(Ui.Card);
            GUILayout.Label("传送自己", Ui.Label);
            GUILayout.BeginHorizontal();
            GUILayout.Label("我传送至", Ui.Label, GUILayout.Width(60f));
            _tpSelfDest = DrawCycle(_tpSelfDest, destCount, DestName(_tpSelfDest), 160f);
            if (GUILayout.Button("传送", Ui.ButtonPrimary, GUILayout.Width(62f), GUILayout.Height(28f)))
            {
                TeleportFromTo(0, _tpSelfDest);
            }

            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.Label("目的地有 " + destCount + " 个：我 / 队友，最后一个是「鼠标位置」。", Ui.Small);
            GUILayout.EndVertical();

            GUILayout.Space(4f);

            // ── 模块 3：传送全部人到此 ──
            GUILayout.BeginVertical(Ui.Card);
            GUILayout.Label("传送全部人", Ui.Label);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("传送全部人到此", Ui.Button, GUILayout.Width(160f), GUILayout.Height(30f)))
            {
                TeleportAllHere();
            }

            GUILayout.Label("所有人（含自己）都放到你现在的位置，不做任何偏移。", Ui.Small);
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();

            GUILayout.Space(4f);

            // ── 模块 4：鼠标快捷传送 ──
            GUILayout.BeginVertical(Ui.Card);
            GUILayout.Label("快捷键", Ui.Label);
            GUILayout.BeginHorizontal();
            if (ToggleButton("鼠标快捷传送", _tpHotkey, true, 132f))
            {
                _tpHotkey = !_tpHotkey;
            }

            KeyCode key = Plugin.TeleportKey != null ? Plugin.TeleportKey.Value : KeyCode.F6;
            GUILayout.Label("打开后按 " + key + " 直接传送到鼠标位置（" + TeleportCooldown.ToString("0.##") + " 秒冷却）。", Ui.Small);
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();

            if (!Mp.InMp)
            {
                GUILayout.Space(4f);
                GUILayout.Label("单机模式：传送直接改本地坐标。联机时由房主通过联机 mod 的传送接口下发，队友会跟着过去。", Ui.Small);
            }
        }

        private string TargetSummary(int targetCount, int destCount, string what)
        {
            if (targetCount <= 1)
            {
                return "当前只有你自己（联机时这里会列出队友）";
            }

            return "共 " + targetCount + " 个可传送对象（我 + 队友），" + destCount + " 个目的地（最后一个是「鼠标位置」）";
        }

        /// <summary>“&lt; 名字 (1/3) &gt;” 循环选择控件；只有一个选项时箭头置灰但仍显示。</summary>
        private int DrawCycle(int index, int count, string label, float width)
        {
            GUILayout.BeginHorizontal(GUILayout.Width(width));

            GUI.enabled = count > 1;
            if (GUILayout.Button("<", Ui.Button, GUILayout.Width(26f), GUILayout.Height(28f)))
            {
                index = (index + count - 1) % Mathf.Max(1, count);
            }

            string text = Shorten(label, 8);
            if (count > 1)
            {
                text += "  " + (index + 1) + "/" + count;
            }

            GUILayout.Label(text, Ui.Label, GUILayout.Height(28f), GUILayout.ExpandWidth(true));

            if (GUILayout.Button(">", Ui.Button, GUILayout.Width(26f), GUILayout.Height(28f)))
            {
                index = (index + 1) % Mathf.Max(1, count);
            }

            GUI.enabled = true;

            GUILayout.EndHorizontal();
            return index;
        }

        private static string Shorten(string text, int max)
        {

            if (string.IsNullOrEmpty(text) || text.Length <= max)
            {
                return text ?? string.Empty;
            }

            return text.Substring(0, max) + "..";
        }

        private static string PositionText(Vector2 position)
        {
            return "(" + position.x.ToString("0.#") + ", " + position.y.ToString("0.#") + ")";
        }

        private string TargetName(int index)
        {
            if (index < 0 || index >= _targets.Count || _targets[index] == null)
            {
                return "-";
            }

            return _targets[index].Name;
        }

        private string DestName(int index)
        {
            return index < _targets.Count ? TargetName(index) : "鼠标位置";
        }

        private void TeleportFromTo(int fromIndex, int toIndex)
        {
            if (fromIndex < 0 || fromIndex >= _targets.Count)
            {
                Status("传送对象无效", false);
                return;
            }

            Body who = _targets[fromIndex].Body;
            if (who == null)
            {
                Status("目标不在场上", false);
                return;
            }

            Vector2 position;
            string where;
            if (toIndex < _targets.Count)
            {
                if (toIndex == fromIndex)
                {
                    Status("起点和终点是同一个人，不用传送", false);
                    return;
                }

                Body dst = _targets[toIndex].Body;
                if (dst == null)
                {
                    Status("目的地不在场上", false);
                    return;
                }

                position = dst.transform.position;
                where = TargetName(toIndex);
            }
            else
            {
                position = GameApi.MouseWorld();
                where = "鼠标位置";
            }

            if (TeleportBody(who, position))
            {
                Status("已把 " + TargetName(fromIndex) + " 传送到 " + where, true);
            }
            else
            {
                Status("传送失败", false);
            }
        }

        private void TeleportAllHere()
        {
            Body me = GameApi.LocalBody;
            if (me == null)
            {
                Status("还没有进入游戏", false);
                return;
            }

            Vector2 here = me.transform.position;
            int ok = 0;
            int fail = 0;

            for (int i = 0; i < _targets.Count; i++)
            {
                Body body = _targets[i] != null ? _targets[i].Body : null;
                if (body == null)
                {
                    continue;
                }

                // 不做任何偏移：这游戏的队友之间本来就没有碰撞
                if (TeleportBody(body, here))
                {
                    ok++;
                }
                else
                {
                    fail++;
                }
            }

            if (ok > 0)
            {
                Status("传送全部人到此：成功 " + ok + " 人" + (fail > 0 ? "，失败 " + fail + " 人" : string.Empty), true);
            }
            else
            {
                Status("传送全部人失败", false);
            }
        }

        /// <summary>优先走联机通道（房主），否则直接改本地坐标。远端身体会在之后补推几次，防止被对方拉回去。</summary>
        private bool TeleportBody(Body body, Vector2 position)
        {
            if (body == null)
            {
                return false;
            }

            if (Mp.Teleport(body, position))
            {
                if (body == GameApi.LocalBody)
                {
                    if (PlayerCamera.main != null)
                    {
                        PlayerCamera.main.transform.position = position;
                    }
                }
                else
                {
                    Plugin.Log.LogInfo("传送（联机通道 Server_TeleportCharacter）：" + PositionText(position));
                    // 远端身体：客户端自己还在发位置，隔一会儿再推两次，盖掉它的旧坐标
                    _tpQueue.Add(new PendingTeleport
                    {
                        Body = body,
                        Position = position,
                        Left = 2,
                        NextAt = Time.unscaledTime + 0.25f
                    });
                }

                return true;
            }

            if (Mp.InMp && body != GameApi.LocalBody)
            {
                Plugin.Log.LogWarning("传送：没找到这个身体对应的 ScavPlayer，只能改本地坐标（联机下可能被对方拉回）");
            }

            try
            {
                body.transform.position = position;

                if (body.rb != null)
                {
                    body.rb.velocity = Vector2.zero;
                    body.rb.angularVelocity = 0f;
                }

                if (body == GameApi.LocalBody && PlayerCamera.main != null)
                {
                    PlayerCamera.main.transform.position = position;
                }

                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>补推远端传送目标。</summary>
        private void TickTeleportReinforce()
        {
            if (_tpQueue.Count == 0)
            {
                return;
            }

            float now = Time.unscaledTime;
            for (int i = _tpQueue.Count - 1; i >= 0; i--)
            {
                PendingTeleport item = _tpQueue[i];
                if (item.Body == null || item.Left <= 0)
                {
                    _tpQueue.RemoveAt(i);
                    continue;
                }

                if (now < item.NextAt)
                {
                    continue;
                }

                item.NextAt = now + 0.3f;
                item.Left--;
                _tpQueue[i] = item;

                if (!Mp.Teleport(item.Body, item.Position))
                {
                    _tpQueue.RemoveAt(i);
                }
            }
        }

        /// <summary>鼠标快捷传送：键盘按下即把自己移到鼠标位置。</summary>
        private void HandleTeleportHotkey()
        {
            if (!_tpHotkey || PanelOpen || GameplayClicksBlocked)
            {
                return;
            }

            if (Time.unscaledTime < _tpReadyAt)
            {
                return;
            }

            KeyCode key = Plugin.TeleportKey != null ? Plugin.TeleportKey.Value : KeyCode.F6;
            if (key == KeyCode.None || !Input.GetKeyDown(key))
            {
                return;
            }

            if (!GameApi.InRun())
            {
                return;
            }

            _tpReadyAt = Time.unscaledTime + TeleportCooldown;

            Vector2 position = GameApi.MouseWorld();
            bool ok = TeleportBody(GameApi.LocalBody, position);
            string message = ok ? "已传送到鼠标位置" : "传送失败";
            Status(message, ok);

            if (ok && PlayerCamera.main != null)
            {
                try
                {
                    PlayerCamera.main.DoAlert(message, false);
                }
                catch
                {
                }
            }
        }
    }
}
