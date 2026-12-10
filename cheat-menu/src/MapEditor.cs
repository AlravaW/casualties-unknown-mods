using System;
using System.Collections.Generic;
using UnityEngine;

namespace CasualtiesCheatMenu
{
    public partial class CheatMenuBehaviour
    {
        // 地图编辑器
        private int _mapPlaceBlock = -1;      // -1 = 未在放置
        private int _mapPlaceLiquid = -1;
        private bool _mapDrain;
        private ushort _mapSelectedId = 1;
        private byte _mapSelectedLiquid = 1;
        private int _mapBrush = 1;
        private int _mapPalette;              // 0 = 方块，1 = 液体
        private float _mapNextAt;

        private string _blockSearch = string.Empty;
        private int _blockPage;
        private Vector2 _blockScroll;

        // 生存类开关
        private bool _tempLock;
        private bool _tempAura;
        private bool _noRagdoll;

        // 物品耐久
        private bool _durabilityMode;

        internal void ToggleDurabilityMode()
        {
            _durabilityMode = !_durabilityMode;
            if (_durabilityMode)
            {
                Status("左键点击地上的物品即可修满耐久，再点一次关闭", true);
            }
        }

        private void HandleDurabilityClick()
        {
            if (!_durabilityMode || PanelOpen)
            {
                return;
            }

            if (!Input.GetMouseButtonDown(0))
            {
                return;
            }

            Vector2 mouse = GameApi.MouseWorld();

            try
            {
                Collider2D[] hits = Physics2D.OverlapCircleAll(mouse, 1.5f);
                Item best = null;
                float bestDistance = float.MaxValue;

                for (int i = 0; i < hits.Length; i++)
                {
                    if (hits[i] == null)
                    {
                        continue;
                    }

                    Item item = hits[i].GetComponent<Item>();
                    if (item == null || item.Stats == null)
                    {
                        continue;
                    }

                    float distance = Vector2.Distance(hits[i].transform.position, mouse);
                    if (distance < bestDistance)
                    {
                        bestDistance = distance;
                        best = item;
                    }
                }

                if (best == null)
                {
                    Status("这里没有物品", false);
                    return;
                }

                float before = best.condition;
                best.condition = 1f;
                Status("耐久已修复：" + best.Stats.fullName + " " + before.ToString("0.00") + " → 1.00", true);
            }
            catch
            {
            }
        }

        // ───────────────────────── 动作 ─────────────────────────

        internal void BeginBlockPlacement(ushort blockId)
        {
            _mapPlaceBlock = blockId;
            _mapPlaceLiquid = -1;
            _mapDrain = false;
            ClosePanel();
            Status("左键放置方块（笔刷 " + _mapBrush + "×" + _mapBrush + "），右键结束", true);
        }

        internal void BeginLiquidPlacement(byte liquidId)
        {
            _mapPlaceLiquid = liquidId;
            _mapPlaceBlock = -1;
            _mapDrain = false;
            ClosePanel();
            Status("左键放置液体（笔刷 " + _mapBrush + "×" + _mapBrush + "），右键结束", true);
        }

        internal void BeginDrainMode()
        {
            _mapDrain = true;
            _mapPlaceBlock = -1;
            _mapPlaceLiquid = -1;
            ClosePanel();
            Status("左键清理周围 3 格内的液体，右键结束", true);
        }

        internal void StopMapAction()
        {
            _mapPlaceBlock = -1;
            _mapPlaceLiquid = -1;
            _mapDrain = false;
        }

        private void HandleMapAction()
        {
            if (_mapPlaceBlock < 0 && _mapPlaceLiquid < 0 && !_mapDrain)
            {
                return;
            }

            if (Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.Escape))
            {
                StopMapAction();
                Status("已结束地图编辑", true);
                return;
            }

            if (!Input.GetMouseButton(0))
            {
                return;
            }

            float now = Time.unscaledTime;
            if (now < _mapNextAt)
            {
                return;
            }

            _mapNextAt = now + 0.08f;

            Vector2 position = GameApi.MouseWorld();

            if (_mapDrain)
            {
                int cleared = GameApi.DrainAt(position, 3);
                if (cleared > 0)
                {
                    Status("清理了 " + cleared + " 格液体", true);
                }

                return;
            }

            if (_mapPlaceLiquid >= 0)
            {
                int placed = GameApi.PlaceLiquid(position, (byte)_mapPlaceLiquid, _mapBrush);
                if (placed > 0)
                {
                    Status("放置液体 " + placed + " 格", true);
                }

                return;
            }

            if (_mapPlaceBlock >= 0)
            {
                GameApi.PlaceBlock(position, (ushort)_mapPlaceBlock, _mapBrush);
            }
        }

        // ───────────────────────── 被动效果 ─────────────────────────

        /// <summary>无惧温差：自己（以及光环内的玩家）体温锁 37。</summary>
        internal void ApplyTemperatureLock()
        {
            if (!_tempLock)
            {
                return;
            }

            Body local = GameApi.LocalBody;
            if (local == null)
            {
                return;
            }

            GameApi.LockTemperature(local);

            if (!_tempAura)
            {
                return;
            }

            try
            {
                List<PlayerProxy> others = Mp.Others();
                for (int i = 0; i < others.Count; i++)
                {
                    Body body = others[i] != null ? others[i].Body : null;
                    if (body == null)
                    {
                        continue;
                    }

                    float radius = Plugin.TempAuraRadius != null ? Plugin.TempAuraRadius.Value : 30f;
                    if (Vector2.Distance(body.transform.position, local.transform.position) <= radius)
                    {
                        GameApi.LockTemperature(body);
                    }
                }
            }
            catch
            {
            }
        }

        internal void ApplyNoRagdoll()
        {
            if (_noRagdoll)
            {
                Body body = GameApi.LocalBody;
                if (body != null)
                {
                    // 锁住水中的失衡条，避免逆流/起跳被限制
                    body.liquidRagdollBar = 0f;
                }

                GameApi.ReleaseGrabbers();
            }
        }

        // ───────────────────────── 界面 ─────────────────────────

        private void DrawMapView()
        {
            DrawBackRow("地图编辑器");

            MapCatalog.EnsureBuilt();

            if (MapCatalog.Blocks.Count == 0)
            {
                GUILayout.Label("方块目录还没建好（进入游戏后自动加载）。", Ui.Small);
                return;
            }

            GUILayout.Label("放置：选方块 → 左键连续放置，右键结束。排水：左键按住清理 3 格内液体。", Ui.Small);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("开始排水（半径 3）", Ui.Button, GUILayout.Height(32f)))
            {
                BeginDrainMode();
            }

            GUILayout.EndHorizontal();

            GUILayout.Space(6f);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("方块", _mapPalette == 0 ? Ui.ButtonActive : Ui.Button, GUILayout.Height(30f)))
            {
                _mapPalette = 0;
            }

            if (GUILayout.Button("液体", _mapPalette == 1 ? Ui.ButtonActive : Ui.Button, GUILayout.Height(30f)))
            {
                _mapPalette = 1;
                MapCatalog.EnsureLiquids();
            }

            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label("笔刷", Ui.Label, GUILayout.Width(36f));
            int brush = Mathf.RoundToInt(GUILayout.HorizontalSlider(_mapBrush, 1f, 5f, GUILayout.Height(16f)));
            if (brush != _mapBrush)
            {
                _mapBrush = brush;
            }

            GUILayout.Label(_mapBrush + "×" + _mapBrush, Ui.Label, GUILayout.Width(46f));
            GUILayout.EndHorizontal();

            if (_mapPalette == 1)
            {
                DrawLiquidPalette();
                return;
            }

            GUILayout.BeginHorizontal();
            GUILayout.Label("搜索", Ui.Label, GUILayout.Width(36f));
            string search = GUILayout.TextField(_blockSearch, Ui.SearchField, GUILayout.Height(24f));
            if (search != _blockSearch)
            {
                _blockSearch = search;
                _blockPage = 0;
            }

            if (GUILayout.Button("清空", Ui.Button, GUILayout.Width(52f), GUILayout.Height(24f)))
            {
                _blockSearch = string.Empty;
                _blockPage = 0;
            }

            GUILayout.EndHorizontal();

            List<MapBlockOption> filtered = new List<MapBlockOption>();
            for (int i = 0; i < MapCatalog.Blocks.Count; i++)
            {
                MapBlockOption entry = MapCatalog.Blocks[i];
                if (Catalog.Match(_blockSearch, entry.Name, entry.FullPinyin, entry.Initials, entry.Id.ToString()))
                {
                    filtered.Add(entry);
                }
            }

            if (filtered.Count == 0)
            {
                GUILayout.Label("没有匹配的方块。", Ui.Small);
                return;
            }

            const int perPage = 36;
            int pages = Mathf.Max(1, (filtered.Count + perPage - 1) / perPage);
            _blockPage = Mathf.Clamp(_blockPage, 0, pages - 1);
            GUILayout.Label("共 " + filtered.Count + " 种，第 " + (_blockPage + 1) + " / " + pages + " 页", Ui.Small);

            _blockScroll = GUILayout.BeginScrollView(_blockScroll, GUILayout.Height(360f));
            int start = _blockPage * perPage;
            int end = Mathf.Min(start + perPage, filtered.Count);

            for (int i = start; i < end; i += 3)
            {
                GUILayout.BeginHorizontal();
                for (int j = 0; j < 3; j++)
                {
                    int index = i + j;
                    if (index >= end)
                    {
                        GUILayout.FlexibleSpace();
                        continue;
                    }

                    MapBlockOption option = filtered[index];
                    bool selected = _mapSelectedId == option.Id;
                    string label = (selected ? "● " : "") + option.Name + "  #" + option.Id;

                    if (GUILayout.Button(label, selected ? Ui.ButtonActive : ItemButtonStyle, GUILayout.Height(36f)))
                    {
                        _mapSelectedId = option.Id;
                        BeginBlockPlacement(option.Id);
                    }
                }

                GUILayout.EndHorizontal();
            }

            GUILayout.EndScrollView();

            GUILayout.BeginHorizontal();
            GUI.enabled = _blockPage > 0;
            if (GUILayout.Button("上一页", Ui.Button, GUILayout.Height(26f)))
            {
                _blockPage--;
                _blockScroll = Vector2.zero;
            }

            GUI.enabled = _blockPage < pages - 1;
            if (GUILayout.Button("下一页", Ui.Button, GUILayout.Height(26f)))
            {
                _blockPage++;
                _blockScroll = Vector2.zero;
            }

            GUI.enabled = true;
            GUILayout.EndHorizontal();
        }

        private void DrawLiquidPalette()
        {
            MapCatalog.EnsureLiquids();

            for (int i = 0; i < MapCatalog.LiquidsList.Count; i++)
            {
                MapLiquidOption option = MapCatalog.LiquidsList[i];
                bool selected = _mapSelectedLiquid == option.Id;

                GUILayout.BeginHorizontal();
                Color previous = GUI.backgroundColor;
                GUI.backgroundColor = option.Color;
                GUILayout.Box(string.Empty, GUILayout.Width(28f), GUILayout.Height(22f));
                GUI.backgroundColor = previous;

                if (GUILayout.Button((selected ? "● " : string.Empty) + option.Name,
                        selected ? Ui.ButtonActive : Ui.Button, GUILayout.Height(28f)))
                {
                    _mapSelectedLiquid = option.Id;
                    BeginLiquidPlacement(option.Id);
                }

                GUILayout.EndHorizontal();
            }

            GUILayout.Space(6f);
            GUILayout.Label("提示：笔刷以鼠标为中心，最小 1×1，最大 5×5，方块与液体共用同一笔刷。", Ui.Small);
        }
    }
}
