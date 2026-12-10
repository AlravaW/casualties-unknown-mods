using System;
using System.Collections.Generic;
using UnityEngine;

namespace CasualtiesCheatMenu
{
    public partial class CheatMenuBehaviour
    {
        private const float WindowWidth = 760f;
        private const float WindowHeight = 740f;

        private static GUIStyle _itemButton;

        private static GUIStyle ItemButtonStyle
        {
            get
            {
                if (_itemButton == null || _itemButtonVersion != Ui.Version)
                {
                    _itemButtonVersion = Ui.Version;
                    _itemButton = new GUIStyle(Ui.Button);
                    _itemButton.imagePosition = ImagePosition.ImageLeft;
                    _itemButton.alignment = TextAnchor.MiddleLeft;
                    _itemButton.padding = new RectOffset(8, 8, 4, 4);
                }

                return _itemButton;
            }
        }

        private static int _itemButtonVersion = -1;

        private void OnGUI()
        {
            if (_monsterEsp || _trapEsp)
            {
                Esp.DrawGui(GameApi.LocalBody, _monsterEsp, _trapEsp);
            }

            if (Plugin.EspDebug != null && Plugin.EspDebug.Value)
            {
                Esp.DebugTestGui();
            }

            if (!_open)
            {
                return;
            }

            Ui.EnsureStyles();
            Ui.ApplySkinFont();

            float width = Mathf.Min(WindowWidth, Screen.width - 40f);
            float height = Mathf.Min(WindowHeight, Screen.height - 40f);
            _windowX = Mathf.Clamp(_windowX, 0f, Mathf.Max(0f, Screen.width - width));
            _windowY = Mathf.Clamp(_windowY, 0f, Mathf.Max(0f, Screen.height - height));

            Rect window = new Rect(_windowX, _windowY, width, height);

            // 阴影 + 面板 + 头部渐变 + 头部金色下划线
            GUI.Box(new Rect(window.x + 7f, window.y + 9f, window.width, window.height), GUIContent.none, Ui.Shadow);
            GUI.Box(window, GUIContent.none, Ui.Window);
            GUI.Box(new Rect(window.x, window.y, window.width, 46f), GUIContent.none, Ui.Header);
            GUI.Box(new Rect(window.x, window.y + 45f, window.width, 1f), GUIContent.none, Ui.HeaderLine);

            HandleDrag(window);

            // ── 头部（标题 / 版本 / 关闭）──
            GUILayout.BeginArea(new Rect(window.x + 16f, window.y + 9f, window.width - 32f, 30f));
            GUILayout.BeginHorizontal();
            GUILayout.Label("未知伤亡", Ui.Title, GUILayout.Height(26f));
            GUILayout.Space(6f);
            GUILayout.Label("作弊菜单", Ui.TitleSub, GUILayout.Height(26f));
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(Ui.IsLight ? "深色" : "浅色", Ui.ButtonQuiet, GUILayout.Width(46f), GUILayout.Height(24f)))
            {
                Ui.ToggleTheme();
                if (Plugin.Theme != null)
                {
                    Plugin.Theme.Value = Ui.ThemeName;
                }
            }

            GUILayout.Label("v" + Plugin.Version, Ui.Tiny, GUILayout.Width(46f), GUILayout.Height(24f));
            GUILayout.Label("F8 开关", Ui.Tiny, GUILayout.Width(52f), GUILayout.Height(24f));
            if (GUILayout.Button("X", Ui.ButtonQuiet, GUILayout.Width(30f), GUILayout.Height(24f)))
            {
                ClosePanel();
                GUILayout.EndHorizontal();
                GUILayout.EndArea();
                return;
            }

            GUILayout.EndHorizontal();
            GUILayout.EndArea();

            // ── 主体 ──
            GUILayout.BeginArea(new Rect(window.x + 16f, window.y + 58f, window.width - 32f, window.height - 68f));

            DrawTargetRow();
            DrawStatus();

            GUILayout.Space(2f);

            switch (_view)
            {
                case View.Items:
                    DrawItemView();
                    break;
                case View.Entities:
                    DrawEntityView();
                    break;
                case View.Skills:
                    DrawSkillView();
                    break;
                case View.States:
                    DrawStateView();
                    break;
                case View.Recipes:
                    DrawRecipeView();
                    break;
                case View.Filters:
                    DrawFilterView();
                    break;
                case View.Liquids:
                    DrawLiquidView();
                    break;
                case View.LiquidPicker:
                    DrawLiquidPicker();
                    break;
                case View.MapEditor:
                    DrawMapView();
                    break;
                case View.AmmoFill:
                    DrawAmmoFillView();
                    break;
                case View.Teleport:
                    DrawTeleportView();
                    break;
                case View.HeldItem:
                    DrawHeldItemView();
                    break;
                case View.Limbs:
                    DrawLimbView();
                    break;
                default:
                    DrawMainView();
                    break;
            }

            GUILayout.EndArea();
        }

        private void HandleDrag(Rect window)
        {
            Rect handle = new Rect(window.x, window.y, window.width, 46f);
            Event current = Event.current;
            Vector2 mouse = current.mousePosition;

            // 右上角留给关闭按钮，不要当成拖动区
            bool overClose = handle.Contains(mouse) && mouse.x > window.xMax - 78f;
            if (overClose)
            {
                _dragging = false;
                return;
            }

            if (current.type == EventType.MouseDown && handle.Contains(mouse) && current.button == 0)
            {
                _dragging = true;
                _dragOffset = mouse - new Vector2(_windowX, _windowY);
                // 注意：这里不能 Use()，否则同一帧的按钮会收不到点击
                return;
            }

            if (current.type == EventType.MouseUp)
            {
                _dragging = false;
            }
            else if (current.type == EventType.MouseDrag && _dragging)
            {
                _windowX = current.mousePosition.x - _dragOffset.x;
                _windowY = current.mousePosition.y - _dragOffset.y;
                current.Use();
            }
        }

        private void DrawTargetRow()
        {
            if (_targets.Count == 0)
            {
                GUILayout.Label("尚未进入游戏", Ui.Label);
                return;
            }

            GUILayout.BeginHorizontal();
            GUILayout.Label("目标：", Ui.Label, GUILayout.Width(48f));

            for (int i = 0; i < _targets.Count; i++)
            {
                TargetInfo target = _targets[i];
                GUIStyle style = i == _targetIndex ? Ui.ButtonActive : Ui.Button;
                if (GUILayout.Button(target.Name, style, GUILayout.Height(26f), GUILayout.Width(110f)))
                {
                    _targetIndex = i;
                }
            }

            if (_targets.Count == 1)
            {
                GUILayout.Label("（联机时这里会列出队友）", Ui.Small);
            }

            GUILayout.EndHorizontal();
        }

        private void DrawStatus()
        {
            if (string.IsNullOrEmpty(_status) || Time.unscaledTime > _statusUntil)
            {
                return;
            }

            GUILayout.Space(2f);
            GUILayout.Box(_status, _statusGood ? Ui.StatusGood : Ui.StatusBad, GUILayout.Height(24f));
        }

        // ───────────────────────── 主界面 ─────────────────────────

        private void DrawMainView()
        {
            GUILayout.Space(6f);

            bool espOnly = Mp.EspOnly;
            if (espOnly)
            {
                GUILayout.BeginVertical(Ui.Card);
                GUILayout.Label("本机模式（客机）", Ui.Label);
                GUILayout.Label("主机没有打开「允许客户端作弊」：下面这些按钮会被主机拒绝，所以置灰；"
                                + "但「怪物预警 / 陷阱提示 / 追踪筛选」是纯本机功能，照常可用。", Ui.Small);
                GUILayout.EndVertical();
                GUILayout.Space(6f);
            }

            GUI.enabled = !espOnly;

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("一键回复", Ui.Button, GUILayout.Height(52f)))
            {
                if (!RouteToHost("ccm heal"))
                {
                    ApplyToTarget("一键回复", GameApi.Heal);
                }
            }

            if (GUILayout.Button("一键吃饱喝足", Ui.Button, GUILayout.Height(52f)))
            {
                if (!RouteToHost("ccm feed"))
                {
                    ApplyToTarget("吃饱喝足", GameApi.Feed);
                }
            }

            if (GUILayout.Button("生成物品", Ui.Button, GUILayout.Height(52f)))
            {
                _view = View.Items;
                _itemPage = 0;
                Catalog.EnsureItems();
            }

            if (GUILayout.Button("生成生物", Ui.Button, GUILayout.Height(52f)))
            {
                _view = View.Entities;
                _entityPage = 0;
                Catalog.RebuildEntities();
            }

            GUILayout.EndHorizontal();

            GUILayout.Space(6f);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("修改技能", Ui.Button, GUILayout.Height(52f)))
            {
                _view = View.Skills;
            }

            if (GUILayout.Button("修改状态", Ui.Button, GUILayout.Height(52f)))
            {
                _view = View.States;
                _stateScroll = Vector2.zero;
            }

            if (GUILayout.Button(_destroyMode ? "破坏中…" : "破坏物品", Ui.Button, GUILayout.Height(52f)))
            {
                _view = View.Main;
                _showBreakOptions = !_showBreakOptions;
            }

            if (GUILayout.Button(GameApi.NoclipOn ? "关闭穿墙" : "开启穿墙", GameApi.NoclipOn ? Ui.ButtonActive : Ui.Button, GUILayout.Height(52f)))
            {
                bool enabled;
                if (GameApi.ToggleNoclip(out enabled))
                {
                    Status(enabled ? "穿墙已开启" : "穿墙已关闭", true);
                }
                else
                {
                    Status("需要先进入游戏", false);
                }
            }

            GUILayout.EndHorizontal();

            GUILayout.Space(6f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("一键机械飞升（四肢 PEO）", Ui.Button, GUILayout.Height(38f)))
            {
                if (!RouteToHost("ccm prosthetics"))
                {
                    ApplyToTarget("机械飞升",
                        GameApi.EquipAllProsthetics,
                        "prosthetics",
                        delegate(Body b) { return !GameApi.HasFullProsthetics(b); });
                }
            }

            if (GUILayout.Button("地图编辑器", Ui.Button, GUILayout.Height(38f)))
            {
                _view = View.MapEditor;
                MapCatalog.EnsureBuilt();
            }

            if (GUILayout.Button("一件填弹", Ui.Button, GUILayout.Height(38f)))
            {
                _view = View.AmmoFill;
            }

            if (GUILayout.Button("传送", Ui.Button, GUILayout.Height(38f)))
            {
                _view = View.Teleport;
            }

            if (GUILayout.Button("手持耐久", Ui.Button, GUILayout.Height(38f)))
            {
                _view = View.HeldItem;
            }

            if (GUILayout.Button("肢体", Ui.Button, GUILayout.Height(38f)))
            {
                _view = View.Limbs;
            }

            GUILayout.EndHorizontal();

            GUILayout.Space(6f);
            GUILayout.BeginHorizontal();
            WorldGeneration worldForLayer = GameApi.World;
            string layerText = worldForLayer != null
                ? "过层：前往第 " + (worldForLayer.biomeDepth + 2) + " 层（当前第 " + (worldForLayer.biomeDepth + 1) + " 层）"
                : "过层：前往下一层（还没进入游戏）";
            GUI.enabled = worldForLayer != null && (!Mp.InMp || Mp.IsHost);
            if (GUILayout.Button(layerText, Ui.Button, GUILayout.Height(34f)))
            {
                int newLayer;
                if (GameApi.SkipLayer(out newLayer))
                {
                    Status("正在过层，前往第 " + newLayer + " 层…", true);
                }
                else
                {
                    Status("跳层失败", false);
                }
            }

            GUI.enabled = true;
            GUILayout.EndHorizontal();

            GUI.enabled = true;

            if (_showBreakOptions)
            {
                GUI.enabled = !espOnly;
                GUILayout.Space(6f);
                GUILayout.BeginVertical(Ui.Card);
                GUILayout.Label("破坏物品：选择模式后左键破坏方块/陷阱/生物，长按连续破坏，右键结束。", Ui.Small);
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("挖掘模式（保留掉落物）", Ui.Button, GUILayout.Height(36f)))
                {
                    _showBreakOptions = false;
                    BeginDestroyMode(true, _destroyContinuous);
                }

                if (GUILayout.Button("超级破坏（不掉落 + 秒杀生物）", Ui.Button, GUILayout.Height(36f)))
                {
                    _showBreakOptions = false;
                    BeginDestroyMode(false, _destroyContinuous);
                }

                GUILayout.EndHorizontal();
                _destroyContinuous = GUILayout.Toggle(_destroyContinuous, " 长按连续破坏");
                GUILayout.EndVertical();
                GUI.enabled = true;
            }

            GUILayout.Space(8f);

            DrawToggleCard();

            GUILayout.Space(10f);

            GUILayout.BeginVertical(Ui.Card, GUILayout.Height(110f));
            Body body = GameApi.LocalBody;
            if (body == null)
            {
                GUILayout.Label("进入一局游戏后，这里会显示实时状态。", Ui.Small);
            }
            else
            {
                GUILayout.Label(string.Format(
                    "血量 {0:0}   脑 {1:0}   血氧 {2:0}   意识 {3:0}   体温 {4:0.0}°C   心情 {5:0}",
                    body.bloodVolume, body.brainHealth, body.bloodOxygen,
                    body.consciousness, body.temperature, body.happiness), Ui.Label);

                Skills skills = body.skills;
                if (skills != null)
                {
                    GUILayout.Label(string.Format("力量 {0}   韧性 {1}   智力 {2}",
                        skills.STR, skills.RES, skills.INT), Ui.Label);
                }

                if (Mp.InMp)
                {
                    GUILayout.Label(Mp.IsHost ? "联机状态：房主（功能全开）" : "联机状态：客机（菜单已禁用）",
                        Mp.IsHost ? Ui.Small : Ui.Small);
                }
            }

            GUILayout.EndVertical();
        }

        private bool _showBreakOptions;

        // ───────────────────────── 作弊开关 ─────────────────────────

        /// <summary>客机本机模式：只保留预警/追踪（纯本地，不需要主机同意）。</summary>
        private void DrawEspOnlyCard()
        {
            GUILayout.BeginVertical(Ui.Card);
            GUILayout.Label("预警 / 追踪（本机功能）", Ui.Label);
            Ui.Section("侦测");
            GUILayout.BeginHorizontal();
            if (ToggleButton("怪物预警", _monsterEsp, true, 116f))
            {
                _monsterEsp = !_monsterEsp;
            }

            if (ToggleButton("陷阱提示", _trapEsp, true, 116f))
            {
                _trapEsp = !_trapEsp;
            }

            if (GUILayout.Button("追踪筛选", Ui.Button, GUILayout.Width(100f), GUILayout.Height(30f)))
            {
                _view = View.Filters;
            }

            GUILayout.EndHorizontal();

            if (_monsterEsp || _trapEsp)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("预警范围", Ui.Label, GUILayout.Width(62f));
                float range = GUILayout.HorizontalSlider(Plugin.EspRange.Value, 15f, 600f, GUILayout.Height(16f));
                if (Mathf.Abs(range - Plugin.EspRange.Value) > 0.5f)
                {
                    Plugin.EspRange.Value = Mathf.Round(range);
                }

                GUILayout.Label(((int)Plugin.EspRange.Value).ToString(), Ui.Label, GUILayout.Width(42f));
                GUILayout.EndHorizontal();
            }

            if (_tempLock && _tempAura)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("光环范围", Ui.Label, GUILayout.Width(62f));
                float aura = GUILayout.HorizontalSlider(Plugin.TempAuraRadius.Value, 5f, 200f, GUILayout.Height(16f));
                if (Mathf.Abs(aura - Plugin.TempAuraRadius.Value) > 0.5f)
                {
                    Plugin.TempAuraRadius.Value = Mathf.Round(aura);
                }

                GUILayout.Label(((int)Plugin.TempAuraRadius.Value) + " 格", Ui.Label, GUILayout.Width(52f));
                GUILayout.EndHorizontal();
            }

            GUILayout.Label("这些只在本机屏幕上画线，不经过主机，所以主机没开「允许客户端作弊」也能用。", Ui.Small);
            GUILayout.EndVertical();
        }

        private void DrawToggleCard()
        {
            if (Mp.EspOnly)
            {
                DrawEspOnlyCard();
                return;
            }

            Body body = GameApi.LocalBody;
            bool marksmanAllowed = body != null && body.charType != 1;
            if (!marksmanAllowed)
            {
                _autoMarksman = false;
            }

            GUILayout.BeginVertical(Ui.Card);
            GUILayout.Label("作弊开关（点一下切换）", Ui.Label);

            // ── 战斗 ──
            Ui.Section("战斗");
            GUILayout.BeginHorizontal();
            if (ToggleButton("枪械快捷键", _autoMarksman, marksmanAllowed, 116f))
            {
                _autoMarksman = !_autoMarksman;
            }

            if (ToggleButton("无限子弹", _infiniteAmmo, true, 116f))
            {
                _infiniteAmmo = !_infiniteAmmo;
            }

            if (ToggleButton("无后坐力", _noRecoil, true, 116f))
            {
                _noRecoil = !_noRecoil;
            }

            if (ToggleButton("快捷换弹", _quickReload, true, 116f))
            {
                _quickReload = !_quickReload;
            }

            if (ToggleButton("压子弹", _pressAmmo, true, 116f))
            {
                _pressAmmo = !_pressAmmo;
            }

            if (ToggleButton("不卡壳", _noJam, true, 116f))
            {
                _noJam = !_noJam;
            }

            GUILayout.EndHorizontal();

            // ── 生存 ──
            Ui.Section("生存");
            GUILayout.BeginHorizontal();
            if (ToggleButton("无限体力", _infiniteStamina, true, 116f))
            {
                _infiniteStamina = !_infiniteStamina;
            }

            if (ToggleButton("无惧温差", _tempLock, true, 116f))
            {
                _tempLock = !_tempLock;
                if (!_tempLock)
                {
                    _tempAura = false;
                }
            }

            if (ToggleButton("扩展光环", _tempAura, _tempLock, 116f))
            {
                _tempAura = !_tempAura;
            }


            if (ToggleButton("无布娃娃", _noRagdoll, true, 116f))
            {
                _noRagdoll = !_noRagdoll;
            }

            if (ToggleButton("物品耐久", _durabilityMode, true, 116f))
            {
                ToggleDurabilityMode();
            }

            GUILayout.EndHorizontal();

            // ── 制造 & 商业 ──
            Ui.Section("制造 & 商业");
            GUILayout.BeginHorizontal();
            if (ToggleButton("制作必成功", _craftAlways, true, 128f))
            {
                _craftAlways = !_craftAlways;
            }

            if (ToggleButton("无需材料", _noMaterials, true, 116f))
            {
                _noMaterials = !_noMaterials;
            }

            if (ToggleButton("商人之友", _merchantFriend, true, 116f))
            {
                _merchantFriend = !_merchantFriend;
            }

            if (ToggleButton("背水一战", _lastStand, true, 116f))
            {
                _lastStand = !_lastStand;
            }

            GUILayout.EndHorizontal();

            // ── 侦测 ──
            Ui.Section("侦测");
            GUILayout.BeginHorizontal();
            if (ToggleButton("怪物预警", _monsterEsp, true, 116f))
            {
                _monsterEsp = !_monsterEsp;
            }

            if (ToggleButton("陷阱提示", _trapEsp, true, 116f))
            {
                _trapEsp = !_trapEsp;
            }

            if (ToggleButton("炮塔不检测", _turretBlind, true, 128f))
            {
                _turretBlind = !_turretBlind;
            }

            GUILayout.EndHorizontal();

            if (_turretBlind)
            {
                GUILayout.Label("炮塔检测时会看你的体温（>32°C 就算看见）：开着这个，炮塔判断你的体温时读到 30°C，也就是说除非你真着火了，否则不会被发现。", Ui.Small);
            }

            if (_quickReload || _pressAmmo)
            {
                KeyCode reloadKey = Plugin.QuickReloadKey != null ? Plugin.QuickReloadKey.Value : KeyCode.F7;
                KeyCode ammoKey = Plugin.PressAmmoKey != null ? Plugin.PressAmmoKey.Value : KeyCode.F9;
                string hint = string.Empty;
                if (_quickReload)
                {
                    hint += "【" + reloadKey + "】换弹：弹匣枪换最满的弹匣（旧弹匣塞回原位→别的容器→掉地上），霰弹/栓动掏单发。";
                }

                if (_pressAmmo)
                {
                    if (hint.Length > 0)
                    {
                        hint += "\n";
                    }

                    hint += "【" + ammoKey + "】压子弹：散装手枪/步枪子弹压满一个弹匣（优先手上那把枪的口径，其次步枪）；"
                            + "压完太重会自动换容器或掉地上。";
                }

                GUILayout.Label(hint, Ui.Small);
            }

            if (_monsterEsp || _trapEsp)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("预警范围", Ui.Label, GUILayout.Width(62f));
                float range = GUILayout.HorizontalSlider(Plugin.EspRange.Value, 15f, 600f, GUILayout.Height(16f));
                if (Mathf.Abs(range - Plugin.EspRange.Value) > 0.5f)
                {
                    Plugin.EspRange.Value = Mathf.Round(range);
                }

                GUILayout.Label(((int)Plugin.EspRange.Value).ToString(), Ui.Label, GUILayout.Width(42f));
                GUILayout.EndHorizontal();
            }

            if (_tempLock && _tempAura)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("光环范围", Ui.Label, GUILayout.Width(62f));
                float aura = GUILayout.HorizontalSlider(Plugin.TempAuraRadius.Value, 5f, 200f, GUILayout.Height(16f));
                if (Mathf.Abs(aura - Plugin.TempAuraRadius.Value) > 0.5f)
                {
                    Plugin.TempAuraRadius.Value = Mathf.Round(aura);
                }

                GUILayout.Label(((int)Plugin.TempAuraRadius.Value) + " 格", Ui.Label, GUILayout.Width(52f));
                GUILayout.EndHorizontal();
            }

            GUILayout.Space(4f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("解锁配方", Ui.Button, GUILayout.Height(32f)))
            {
                _view = View.Recipes;
                _recipePage = 0;
                _recipeSearch = string.Empty;
                Catalog.RebuildRecipes();
            }

            if (GUILayout.Button("追踪筛选", Ui.Button, GUILayout.Height(32f)))
            {
                _view = View.Filters;
            }

            if (GUILayout.Button("液体编辑器", Ui.Button, GUILayout.Height(32f)))
            {
                _view = View.Liquids;
                LiquidCatalog.EnsureBuilt();
            }

            GUILayout.EndHorizontal();

            GUILayout.EndVertical();
        }

        private static bool ToggleButton(string label, bool value, bool enabled, float width)
        {
            GUI.enabled = enabled;
            GUIStyle style = value ? Ui.ButtonActive : Ui.Button;
            bool clicked = GUILayout.Button((value ? "● " : "") + label, style,
                GUILayout.Width(width), GUILayout.Height(30f));
            GUI.enabled = true;
            return clicked;
        }

        // ───────────────────────── 配方 ─────────────────────────

        private void DrawRecipeView()
        {
            DrawBackRow("解锁配方");

            GUILayout.BeginHorizontal();
            GUILayout.Label("搜索", Ui.Label, GUILayout.Width(36f));
            string search = GUILayout.TextField(_recipeSearch, Ui.SearchField, GUILayout.Height(24f));
            if (search != _recipeSearch)
            {
                _recipeSearch = search;
                _recipePage = 0;
            }

            if (GUILayout.Button("清空", Ui.Button, GUILayout.Width(52f), GUILayout.Height(24f)))
            {
                _recipeSearch = string.Empty;
                _recipePage = 0;
            }

            if (GUILayout.Button("刷新", Ui.Button, GUILayout.Width(52f), GUILayout.Height(24f)))
            {
                Catalog.RebuildRecipes();
            }

            if (GUILayout.Button("全部解锁", Ui.Button, GUILayout.Width(90f), GUILayout.Height(24f)))
            {
                UnlockAllRecipes();
            }

            GUILayout.EndHorizontal();

            GUILayout.Label("点条目单独解锁；顶部目标选谁就解锁给谁（联机队友需要在线）。", Ui.Small);

            List<RecipeEntry> filtered = FilterRecipes();
            if (filtered.Count == 0)
            {
                GUILayout.Label(Catalog.RecipesList.Count == 0 ? "配方列表还没建好（进入游戏后自动加载）。" : "没有匹配的配方。", Ui.Small);
                return;
            }

            int perPage = 42;
            int pages = Mathf.Max(1, (filtered.Count + perPage - 1) / perPage);
            _recipePage = Mathf.Clamp(_recipePage, 0, pages - 1);

            GUILayout.Label("共 " + filtered.Count + " 条，第 " + (_recipePage + 1) + " / " + pages + " 页", Ui.Small);

            _recipeScroll = GUILayout.BeginScrollView(_recipeScroll, GUILayout.Height(400f));
            int start = _recipePage * perPage;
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

                    RecipeEntry entry = filtered[index];
                    bool unlocked = entry.Recipe != null && entry.Recipe.hasMadeBefore && entry.Recipe.specialKnown;
                    string label = (unlocked ? "● " : "") + entry.Name;

                    if (GUILayout.Button(label, unlocked ? Ui.ButtonActive : ItemButtonStyle, GUILayout.Height(38f)))
                    {
                        UnlockOne(entry);
                    }
                }

                GUILayout.EndHorizontal();
            }

            GUILayout.EndScrollView();

            GUILayout.BeginHorizontal();
            GUI.enabled = _recipePage > 0;
            if (GUILayout.Button("上一页", Ui.Button, GUILayout.Height(26f)))
            {
                _recipePage--;
                _recipeScroll = Vector2.zero;
            }

            GUI.enabled = _recipePage < pages - 1;
            if (GUILayout.Button("下一页", Ui.Button, GUILayout.Height(26f)))
            {
                _recipePage++;
                _recipeScroll = Vector2.zero;
            }

            GUI.enabled = true;
            GUILayout.EndHorizontal();
        }

        // ───────────────────────── 追踪筛选 ─────────────────────────

        private void DrawFilterView()
        {
            DrawBackRow("追踪筛选");

            GUILayout.Label("取消勾选后该类目标不再显示；默认全部勾选。", Ui.Small);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("全选", Ui.Button, GUILayout.Width(80f), GUILayout.Height(26f)))
            {
                Esp.Disabled.Clear();
                SaveFilter();
            }

            if (GUILayout.Button("全不选", Ui.Button, GUILayout.Width(80f), GUILayout.Height(26f)))
            {
                for (int i = 0; i < Esp.FilterItems.Length; i++)
                {
                    Esp.Disabled.Add(Esp.FilterItems[i][0]);
                }

                SaveFilter();
            }

            GUILayout.EndHorizontal();
            GUILayout.Space(8f);

            for (int i = 0; i < Esp.FilterItems.Length; i++)
            {
                string key = Esp.FilterItems[i][0];
                string label = Esp.FilterItems[i][1];
                bool enabled = !Esp.Disabled.Contains(key);

                bool newValue = GUILayout.Toggle(enabled, "  " + label, GUILayout.Height(24f));
                if (newValue == enabled)
                {
                    continue;
                }

                if (newValue)
                {
                    Esp.Disabled.Remove(key);
                }
                else
                {
                    Esp.Disabled.Add(key);
                }

                SaveFilter();
            }
        }

        private static void SaveFilter()
        {
            if (Plugin.EspDisabled != null)
            {
                Plugin.EspDisabled.Value = Esp.DisabledString();
            }
        }

        private List<RecipeEntry> FilterRecipes()        {
            List<RecipeEntry> result = new List<RecipeEntry>();
            for (int i = 0; i < Catalog.RecipesList.Count; i++)
            {
                RecipeEntry entry = Catalog.RecipesList[i];
                if (!Catalog.Match(_recipeSearch, entry.Name, entry.FullPinyin, entry.Initials, entry.Id))
                {
                    continue;
                }

                result.Add(entry);
            }

            return result;
        }

        private void UnlockOne(RecipeEntry entry)
        {
            TargetInfo target = CurrentTarget;
            if (target == null || target.Body == null)
            {
                Status("还没有进入游戏", false);
                return;
            }

            int index = GameApi.UnlockRecipe(entry.Recipe);
            if (index >= 0 && target.Remote)
            {
                Mp.UnlockRecipesFor(target.Body, new List<int> { index });
            }

            Status("已解锁 " + entry.Name + " → " + target.Name, true);
        }

        private void UnlockAllRecipes()
        {
            TargetInfo target = CurrentTarget;
            if (target == null)
            {
                Status("还没有进入游戏", false);
                return;
            }

            List<int> indices = GameApi.UnlockAllRecipes();
            if (target.Remote)
            {
                Mp.UnlockRecipesFor(target.Body, indices);
            }

            Catalog.RebuildRecipes();
            Status("已解锁 " + indices.Count + " 条配方 → " + target.Name, true);
        }

        // ───────────────────────── 物品 ─────────────────────────

        private void DrawItemView()
        {
            DrawBackRow("生成物品");

            GUILayout.BeginHorizontal();
            GUILayout.Label("搜索", Ui.Label, GUILayout.Width(36f));
            string search = GUILayout.TextField(_itemSearch, Ui.SearchField, GUILayout.Height(24f));
            if (search != _itemSearch)
            {
                _itemSearch = search;
                _itemPage = 0;
            }

            if (GUILayout.Button("清空", Ui.Button, GUILayout.Width(52f), GUILayout.Height(24f)))
            {
                _itemSearch = string.Empty;
                _itemPage = 0;
            }

            GUILayout.EndHorizontal();

            GUILayout.Label("支持中文 / 全拼（shuitong）/ 首字母（st）/ 缩写（shuit）/ ID", Ui.Small);

            // 生成耐久：和原版 spawn 的那个 0–1 数值一样，生成时就带上，不用事后修
            GUILayout.BeginHorizontal();
            GUILayout.Label("生成耐久", Ui.Label, GUILayout.Width(60f));
            float spawnCond = GUILayout.HorizontalSlider(_spawnCondition, 0f, 1f, GUILayout.Height(16f));
            if (Mathf.Abs(spawnCond - _spawnCondition) > 0.001f)
            {
                _spawnCondition = Mathf.Round(spawnCond * 100f) / 100f;
            }

            GUILayout.Label((_spawnCondition * 100f).ToString("0") + "%", Ui.Label, GUILayout.Width(46f));
            if (GUILayout.Button("满耐久", Ui.Button, GUILayout.Width(70f), GUILayout.Height(22f)))
            {
                _spawnCondition = 1f;
            }

            GUILayout.EndHorizontal();

            DrawCategoryRow(Catalog.ItemCategories, ref _itemCategory, ref _itemPage);

            List<ItemEntry> filtered = FilterItems();
            if (filtered.Count == 0)
            {
                GUILayout.Label(Catalog.Items.Count == 0 ? "物品目录还没建好，进入游戏后自动加载。" : "没有匹配的物品。", Ui.Small);
                return;
            }

            int perPage = 42;
            int pages = Mathf.Max(1, (filtered.Count + perPage - 1) / perPage);
            _itemPage = Mathf.Clamp(_itemPage, 0, pages - 1);

            GUILayout.Label("共 " + filtered.Count + " 件，第 " + (_itemPage + 1) + " / " + pages + " 页", Ui.Small);

            _itemScroll = GUILayout.BeginScrollView(_itemScroll, GUILayout.Height(430f));
            int start = _itemPage * perPage;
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

                    ItemEntry entry = filtered[index];
                    GUIContent content = entry.IconTexture != null
                        ? new GUIContent(" " + entry.Name, entry.IconTexture)
                        : new GUIContent(entry.Name);

                    if (GUILayout.Button(content, ItemButtonStyle, GUILayout.Height(40f)))
                    {
                        string condArg = _spawnCondition.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
                        if (RouteToHost("ccm give " + entry.Id + " " + condArg))
                        {
                            continue;
                        }

                        TargetInfo target = CurrentTarget;
                        bool ok = target != null && GameApi.GiveItem(target.Body, entry.Id, _spawnCondition);
                        Status(ok ? "已获得 " + entry.Name + "（耐久 " + (_spawnCondition * 100f).ToString("0") + "%）"
                                  : "生成失败：" + entry.Id, ok);
                    }
                }

                GUILayout.EndHorizontal();
            }

            GUILayout.EndScrollView();

            GUILayout.BeginHorizontal();
            GUI.enabled = _itemPage > 0;
            if (GUILayout.Button("上一页", Ui.Button, GUILayout.Height(26f)))
            {
                _itemPage--;
                _itemScroll = Vector2.zero;
            }

            GUI.enabled = _itemPage < pages - 1;
            if (GUILayout.Button("下一页", Ui.Button, GUILayout.Height(26f)))
            {
                _itemPage++;
                _itemScroll = Vector2.zero;
            }

            GUI.enabled = true;
            GUILayout.EndHorizontal();
        }

        private List<ItemEntry> FilterItems()
        {
            List<ItemEntry> result = new List<ItemEntry>();
            for (int i = 0; i < Catalog.Items.Count; i++)
            {
                ItemEntry entry = Catalog.Items[i];
                if (_itemCategory != "全部" && entry.Category != _itemCategory)
                {
                    continue;
                }

                if (!Catalog.Match(_itemSearch, entry.Name, entry.FullPinyin, entry.Initials, entry.Id))
                {
                    continue;
                }

                result.Add(entry);
            }

            return result;
        }

        // ───────────────────────── 生物 ─────────────────────────

        private void DrawEntityView()
        {
            DrawBackRow("生成生物");

            GUILayout.BeginHorizontal();
            GUILayout.Label("搜索", Ui.Label, GUILayout.Width(36f));
            string search = GUILayout.TextField(_entitySearch, Ui.SearchField, GUILayout.Height(24f));
            if (search != _entitySearch)
            {
                _entitySearch = search;
                _entityPage = 0;
            }

            if (GUILayout.Button("清空", Ui.Button, GUILayout.Width(52f), GUILayout.Height(24f)))
            {
                _entitySearch = string.Empty;
                _entityPage = 0;
            }

            if (GUILayout.Button("刷新", Ui.Button, GUILayout.Width(52f), GUILayout.Height(24f)))
            {
                Catalog.RebuildEntities();
            }

            GUILayout.EndHorizontal();

            GUILayout.Label("点一下生物，面板会关闭，然后左键放置、右键结束。", Ui.Small);

            DrawCategoryRow(Catalog.EntityCategories, ref _entityCategory, ref _entityPage);

            List<EntityEntry> filtered = FilterEntities();
            if (filtered.Count == 0)
            {
                GUILayout.Label(Catalog.Entities.Count == 0 ? "生物目录为空（可能还没进入世界）。" : "没有匹配的生物。", Ui.Small);
                return;
            }

            int perPage = 27;
            int pages = Mathf.Max(1, (filtered.Count + perPage - 1) / perPage);
            _entityPage = Mathf.Clamp(_entityPage, 0, pages - 1);

            GUILayout.Label("共 " + filtered.Count + " 种，第 " + (_entityPage + 1) + " / " + pages + " 页", Ui.Small);

            _entityScroll = GUILayout.BeginScrollView(_entityScroll, GUILayout.Height(430f));
            int start = _entityPage * perPage;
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

                    EntityEntry entry = filtered[index];
                    GUIContent content = entry.IconTexture != null
                        ? new GUIContent(" " + entry.Name, entry.IconTexture)
                        : new GUIContent(entry.Name);

                    if (GUILayout.Button(content, ItemButtonStyle, GUILayout.Height(40f)))
                    {
                        BeginPlacement(entry.Id, entry.Name);
                        return;
                    }
                }

                GUILayout.EndHorizontal();
            }

            GUILayout.EndScrollView();

            GUILayout.BeginHorizontal();
            GUI.enabled = _entityPage > 0;
            if (GUILayout.Button("上一页", Ui.Button, GUILayout.Height(26f)))
            {
                _entityPage--;
                _entityScroll = Vector2.zero;
            }

            GUI.enabled = _entityPage < pages - 1;
            if (GUILayout.Button("下一页", Ui.Button, GUILayout.Height(26f)))
            {
                _entityPage++;
                _entityScroll = Vector2.zero;
            }

            GUI.enabled = true;
            GUILayout.EndHorizontal();
        }

        private List<EntityEntry> FilterEntities()
        {
            List<EntityEntry> result = new List<EntityEntry>();
            for (int i = 0; i < Catalog.Entities.Count; i++)
            {
                EntityEntry entry = Catalog.Entities[i];
                if (_entityCategory != "全部" && entry.Category != _entityCategory)
                {
                    continue;
                }

                if (!Catalog.Match(_entitySearch, entry.Name, entry.FullPinyin, entry.Initials, entry.Id))
                {
                    continue;
                }

                result.Add(entry);
            }

            return result;
        }

        // ───────────────────────── 技能 / 状态 ─────────────────────────

        private void DrawSkillView()
        {
            DrawBackRow("修改技能");

            Body body = CurrentTarget != null ? CurrentTarget.Body : null;
            if (body == null || body.skills == null)
            {
                GUILayout.Label("还没有进入游戏。", Ui.Small);
                return;
            }

            GUILayout.Label("等级范围 1 – 40（超过 40 游戏会崩溃，已强制限位）：拖动滑条或点按钮调整，修改后自动重置本级经验。", Ui.Small);
            GUILayout.Space(6f);

            DrawSkillRow(body, 0, "力量 STR");
            DrawSkillRow(body, 1, "韧性 RES");
            DrawSkillRow(body, 2, "智力 INT");
        }

        private readonly int[] _skillPending = { -1, -1, -1 };

        private void DrawSkillRow(Body body, int index, string label)
        {
            int value = GameApi.GetSkill(body, index);

            GUILayout.BeginVertical(Ui.Card);
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, Ui.Label, GUILayout.Width(110f));
            GUILayout.Label(value.ToString(), Ui.Title, GUILayout.Width(50f));

            if (GUILayout.Button("−", Ui.Button, GUILayout.Width(40f), GUILayout.Height(30f)))
            {
                int target = Mathf.Clamp(value - 1, 0, GameApi.MaxSkill);
                if (!RouteToHost("ccm skill " + index + " " + target))
                {
                    ApplyToTarget(label, delegate(Body b) { GameApi.SetSkill(b, index, target); },
                        "skill" + index, delegate(Body b) { return GameApi.GetSkill(b, index) != target; });
                }
            }

            if (GUILayout.Button("+", Ui.Button, GUILayout.Width(40f), GUILayout.Height(30f)))
            {
                int target = Mathf.Clamp(value + 1, 0, GameApi.MaxSkill);
                if (!RouteToHost("ccm skill " + index + " " + target))
                {
                    ApplyToTarget(label, delegate(Body b) { GameApi.SetSkill(b, index, target); },
                        "skill" + index, delegate(Body b) { return GameApi.GetSkill(b, index) != target; });
                }
            }

            if (GUILayout.Button("设为 10", Ui.Button, GUILayout.Width(70f), GUILayout.Height(30f)))
            {
                if (!RouteToHost("ccm skill " + index + " 10"))
                {
                    ApplyToTarget(label, delegate(Body b) { GameApi.SetSkill(b, index, 10); },
                        "skill" + index, delegate(Body b) { return GameApi.GetSkill(b, index) != 10; });
                }
            }

            if (GUILayout.Button("设为 40", Ui.Button, GUILayout.Width(70f), GUILayout.Height(30f)))
            {
                if (!RouteToHost("ccm skill " + index + " 40"))
                {
                    ApplyToTarget(label, delegate(Body b) { GameApi.SetSkill(b, index, 40); },
                        "skill" + index, delegate(Body b) { return GameApi.GetSkill(b, index) != 40; });
                }
            }

            GUILayout.EndHorizontal();

            // 1 – 40 拖动滑条：拖动时本地即时生效，松手再走一次正常提交（联机/提示都照顾到）
            GUILayout.BeginHorizontal();
            GUILayout.Label("1", Ui.Small, GUILayout.Width(16f));
            int slider = Mathf.RoundToInt(GUILayout.HorizontalSlider(
                Mathf.Clamp(value, 1, GameApi.MaxSkill), 1f, GameApi.MaxSkill, GUILayout.Height(16f)));
            GUILayout.Label(GameApi.MaxSkill.ToString(), Ui.Small, GUILayout.Width(24f));
            GUILayout.EndHorizontal();

            if (slider != value)
            {
                _skillPending[index] = slider;

                TargetInfo current = CurrentTarget;
                if (current != null && !current.Remote)
                {
                    try
                    {
                        GameApi.SetSkill(body, index, slider);
                    }
                    catch
                    {
                    }
                }
            }
            else if (_skillPending[index] >= 0 && !Input.GetMouseButton(0))
            {
                int pending = _skillPending[index];
                _skillPending[index] = -1;
                if (!RouteToHost("ccm skill " + index + " " + pending))
                {
                    ApplyToTarget(label, delegate(Body b) { GameApi.SetSkill(b, index, pending); },
                        "skill" + index, delegate(Body b) { return GameApi.GetSkill(b, index) != pending; });
                }
            }

            GUILayout.EndVertical();
        }

        private StateDef _sliderState;
        private float _sliderValue;

        private void DrawStateView()
        {
            DrawBackRow("修改状态");

            Body body = CurrentTarget != null ? CurrentTarget.Body : null;
            if (body == null)
            {
                GUILayout.Label("还没有进入游戏。", Ui.Small);
                return;
            }

            GUILayout.Label("这些是底层数值；状态图标（moodle）由游戏每帧根据它们计算。拖动滑条松手才会写入。", Ui.Small);
            GUILayout.Space(4f);

            List<StateDef> states = GameApi.States();
            _stateScroll = GUILayout.BeginScrollView(_stateScroll, GUILayout.Height(520f));

            for (int i = 0; i < states.Count; i++)
            {
                StateDef state = states[i];
                float value = state.Get(body);
                bool draggingThis = _sliderState != null && _sliderState.Name == state.Name;
                float display = draggingThis ? _sliderValue : value;

                GUILayout.BeginVertical(Ui.Card);
                GUILayout.BeginHorizontal();
                GUILayout.Label(state.Name, Ui.Label, GUILayout.Width(90f));
                GUILayout.Label(((int)display).ToString() + (state.Unit != null ? " " + state.Unit : ""),
                    Ui.Label, GUILayout.Width(70f));

                if (state.Computed)
                {
                    GUILayout.Label(GameApi.IsLocked(state) ? "锁定中" : "每帧重算", Ui.Small, GUILayout.Width(62f));
                }

                float newValue = GUILayout.HorizontalSlider(display, state.Min, state.Max, GUILayout.Height(18f));
                if (Mathf.Abs(newValue - display) > 0.01f)
                {
                    _sliderState = state;
                    _sliderValue = newValue;
                }

                // 松手判定：这里不能用 Event.MouseUp —— IMGUI 控件会把该事件标记为 Used
                if (draggingThis && !Input.GetMouseButton(0))
                {
                    float targetValue = _sliderValue;
                    _sliderState = null;

                    if (!RouteToHost("ccm state " + state.Name + " " +
                                     targetValue.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)))
                    {
                        ApplyToTarget(state.Name,
                            delegate(Body b) { state.Set(b, targetValue); },
                            "state:" + state.Name,
                            delegate(Body b) { return Mathf.Abs(state.Get(b) - targetValue) > 0.5f; });

                        if (state.Computed)
                        {
                            GameApi.LockState(state, targetValue);
                        }
                    }
                }

                if (GUILayout.Button("满", Ui.Button, GUILayout.Width(40f), GUILayout.Height(24f)))
                {
                    if (!RouteToHost("ccm state " + state.Name + " " +
                                     state.Max.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)))
                    {
                        ApplyToTarget(state.Name,
                            delegate(Body b) { state.Set(b, state.Max); },
                            "state:" + state.Name,
                            delegate(Body b) { return Mathf.Abs(state.Get(b) - state.Max) > 0.5f; });
                    }
                }

                if (GUILayout.Button("默认", Ui.Button, GUILayout.Width(54f), GUILayout.Height(24f)))
                {
                    if (!RouteToHost("ccm state " + state.Name + " " +
                                     state.Default.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)))
                    {
                        ApplyToTarget(state.Name,
                            delegate(Body b) { state.Set(b, state.Default); },
                            "state:" + state.Name,
                            delegate(Body b) { return Mathf.Abs(state.Get(b) - state.Default) > 0.5f; });
                    }
                }

                GUILayout.EndHorizontal();
                GUILayout.EndVertical();
            }

            GUILayout.EndScrollView();
        }

        // ───────────────────────── 公共控件 ─────────────────────────

        private void DrawBackRow(string title)
        {
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("← 返回", Ui.Button, GUILayout.Width(80f), GUILayout.Height(26f)))
            {
                _view = View.Main;
            }

            GUILayout.Label(title, Ui.Label);
            GUILayout.EndHorizontal();
            GUILayout.Space(4f);
        }

        private void DrawCategoryRow(List<string> categories, ref string current, ref int page)
        {
            GUILayout.BeginHorizontal();
            for (int i = 0; i < categories.Count; i++)
            {
                string category = categories[i];
                string label = category == "全部" ? "全部" : Catalog.CategoryLabel(category);
                GUIStyle style = current == category ? Ui.ButtonActive : Ui.Button;
                if (GUILayout.Button(label, style, GUILayout.Height(24f), GUILayout.Width(78f)))
                {
                    current = category;
                    page = 0;
                }
            }

            GUILayout.EndHorizontal();
        }
    }
}
