using System;
using System.Collections.Generic;
using UnityEngine;

namespace CasualtiesCheatMenu
{
    public partial class CheatMenuBehaviour
    {
        private string _liquidContainerId;
        private readonly List<LiquidMixEntry> _mix = new List<LiquidMixEntry>();
        private string _containerSearch = string.Empty;
        private int _containerPage;
        private Vector2 _containerScroll;

        private int _liquidPickIndex = -1;
        private string _liquidPickSearch = string.Empty;
        private int _liquidPickPage;
        private Vector2 _liquidPickScroll;

        private Vector2 _mixScroll;
        private Vector2 _liquidRecipeScroll;
        private string _recipeName = string.Empty;
        private LiquidRecipe _liquidPending;

        // ───────────────────────── 液体编辑器 ─────────────────────────

        private void DrawLiquidView()
        {
            DrawBackRow("液体编辑器");

            LiquidCatalog.EnsureBuilt();
            LiquidCatalog.EnsureRecipesLoaded();

            if (string.IsNullOrEmpty(_liquidContainerId))
            {
                DrawContainerPicker();
                return;
            }

            ContainerEntry container = LiquidCatalog.FindContainer(_liquidContainerId);
            if (container == null)
            {
                _liquidContainerId = null;
                return;
            }

            GUILayout.BeginHorizontal();
            GUILayout.Label("容器：" + container.Name, Ui.Label);
            GUILayout.Label("容量 " + container.Capacity.ToString("0") + " mL", Ui.Small, GUILayout.Width(100f));
            if (GUILayout.Button("更换", Ui.Button, GUILayout.Width(60f), GUILayout.Height(24f)))
            {
                _liquidContainerId = null;
                _mix.Clear();
                return;
            }

            GUILayout.EndHorizontal();

            if (GUILayout.Button("＋ 添加液体（默认 水 1mL）", Ui.Button, GUILayout.Height(28f)))
            {
                AddMixEntry(container);
            }

            _mixScroll = GUILayout.BeginScrollView(_mixScroll, GUILayout.Height(240f));

            if (_mix.Count == 0)
            {
                GUILayout.Label("还没有液体，点上面的加号添加。", Ui.Small);
            }

            for (int i = 0; i < _mix.Count; i++)
            {
                DrawMixRow(i, container);
            }

            GUILayout.EndScrollView();

            float total = TotalMix();
            GUILayout.Label("总计 " + total.ToString("0.#") + " / " + container.Capacity.ToString("0") + " mL",
                Ui.Label);

            GUILayout.BeginHorizontal();
            GUI.enabled = _mix.Count > 0 && total > 0f;
            if (GUILayout.Button("生成（左键放置 / 右键结束）", Ui.Button, GUILayout.Height(32f)))
            {
                BeginLiquidPlacement(container);
            }

            GUI.enabled = true;
            GUILayout.EndHorizontal();

            GUILayout.Space(6f);
            GUILayout.Label("配方", Ui.Label);
            GUILayout.BeginHorizontal();
            _recipeName = GUILayout.TextField(_recipeName, Ui.SearchField, GUILayout.Height(24f));
            if (GUILayout.Button("保存配方", Ui.Button, GUILayout.Width(90f), GUILayout.Height(24f)))
            {
                SaveCurrentRecipe(container);
            }

            GUILayout.EndHorizontal();

            _liquidRecipeScroll = GUILayout.BeginScrollView(_liquidRecipeScroll, GUILayout.Height(150f));
            if (LiquidCatalog.Recipes.Count == 0)
            {
                GUILayout.Label("还没有保存的配方。", Ui.Small);
            }

            for (int i = 0; i < LiquidCatalog.Recipes.Count; i++)
            {
                DrawRecipeRow(i);
            }

            GUILayout.EndScrollView();
        }

        private void DrawContainerPicker()
        {
            GUILayout.Label("选择要装液体的容器", Ui.Label);

            GUILayout.BeginHorizontal();
            GUILayout.Label("搜索", Ui.Label, GUILayout.Width(36f));
            string search = GUILayout.TextField(_containerSearch, Ui.SearchField, GUILayout.Height(24f));
            if (search != _containerSearch)
            {
                _containerSearch = search;
                _containerPage = 0;
            }

            if (GUILayout.Button("清空", Ui.Button, GUILayout.Width(52f), GUILayout.Height(24f)))
            {
                _containerSearch = string.Empty;
                _containerPage = 0;
            }

            GUILayout.EndHorizontal();

            List<ContainerEntry> filtered = new List<ContainerEntry>();
            for (int i = 0; i < LiquidCatalog.Containers.Count; i++)
            {
                ContainerEntry entry = LiquidCatalog.Containers[i];
                if (Catalog.Match(_containerSearch, entry.Name, entry.FullPinyin, entry.Initials, entry.Id))
                {
                    filtered.Add(entry);
                }
            }

            if (filtered.Count == 0)
            {
                GUILayout.Label("没有匹配的容器。", Ui.Small);
                return;
            }

            const int perPage = 30;
            int pages = Mathf.Max(1, (filtered.Count + perPage - 1) / perPage);
            _containerPage = Mathf.Clamp(_containerPage, 0, pages - 1);
            GUILayout.Label("共 " + filtered.Count + " 种，第 " + (_containerPage + 1) + " / " + pages + " 页", Ui.Small);

            _containerScroll = GUILayout.BeginScrollView(_containerScroll, GUILayout.Height(430f));
            int start = _containerPage * perPage;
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

                    ContainerEntry entry = filtered[index];
                    string label = entry.Name + "  " + entry.Capacity.ToString("0") + "mL";
                    GUIContent content = entry.Icon != null
                        ? new GUIContent(" " + label, entry.Icon)
                        : new GUIContent(label);

                    if (GUILayout.Button(content, ItemButtonStyle, GUILayout.Height(40f)))
                    {
                        _liquidContainerId = entry.Id;
                        _mix.Clear();
                        return;
                    }
                }

                GUILayout.EndHorizontal();
            }

            GUILayout.EndScrollView();

            GUILayout.BeginHorizontal();
            GUI.enabled = _containerPage > 0;
            if (GUILayout.Button("上一页", Ui.Button, GUILayout.Height(26f)))
            {
                _containerPage--;
                _containerScroll = Vector2.zero;
            }

            GUI.enabled = _containerPage < pages - 1;
            if (GUILayout.Button("下一页", Ui.Button, GUILayout.Height(26f)))
            {
                _containerPage++;
                _containerScroll = Vector2.zero;
            }

            GUI.enabled = true;
            GUILayout.EndHorizontal();
        }

        private void DrawMixRow(int index, ContainerEntry container)
        {
            LiquidMixEntry entry = _mix[index];
            LiquidOption option = LiquidCatalog.FindLiquid(entry.LiquidId);
            string liquidName = option != null ? option.Name : entry.LiquidId;

            GUILayout.BeginHorizontal();

            Color savedColor = GUI.backgroundColor;
            if (option != null)
            {
                GUI.backgroundColor = option.Color;
            }

            if (GUILayout.Button(liquidName + " ▾", Ui.Button, GUILayout.Width(128f), GUILayout.Height(24f)))
            {
                _liquidPickIndex = index;
                _liquidPickSearch = string.Empty;
                _liquidPickPage = 0;
                _view = View.LiquidPicker;
            }

            GUI.backgroundColor = savedColor;

            float others = TotalMix() - entry.Amount;
            float max = Mathf.Max(0f, container.Capacity - others);

            float amount = GUILayout.HorizontalSlider(Mathf.Clamp(entry.Amount, 0f, max), 0f, max, GUILayout.Height(16f));
            if (Mathf.Abs(amount - entry.Amount) > 0.01f)
            {
                entry.Amount = Mathf.Round(amount);
            }

            GUILayout.Label(entry.Amount.ToString("0.#") + " mL", Ui.Label, GUILayout.Width(64f));

            if (GUILayout.Button("−10", Ui.Button, GUILayout.Width(44f), GUILayout.Height(24f)))
            {
                AdjustMix(index, -10f, container);
            }

            if (GUILayout.Button("−1", Ui.Button, GUILayout.Width(38f), GUILayout.Height(24f)))
            {
                AdjustMix(index, -1f, container);
            }

            if (GUILayout.Button("+1", Ui.Button, GUILayout.Width(38f), GUILayout.Height(24f)))
            {
                AdjustMix(index, 1f, container);
            }

            if (GUILayout.Button("+10", Ui.Button, GUILayout.Width(44f), GUILayout.Height(24f)))
            {
                AdjustMix(index, 10f, container);
            }

            if (GUILayout.Button("×", Ui.Button, GUILayout.Width(28f), GUILayout.Height(24f)))
            {
                _mix.RemoveAt(index);
            }

            GUILayout.EndHorizontal();
        }

        private void DrawRecipeRow(int index)
        {
            LiquidRecipe recipe = LiquidCatalog.Recipes[index];
            ContainerEntry container = LiquidCatalog.FindContainer(recipe.ContainerId);

            float total = 0f;
            for (int i = 0; i < recipe.Mix.Count; i++)
            {
                total += recipe.Mix[i].Amount;
            }

            string containerName = container != null ? container.Name : recipe.ContainerId;
            GUILayout.BeginHorizontal();
            GUILayout.Label(recipe.Name + "   " + containerName + "  " + total.ToString("0") + "mL", Ui.Label);

            if (GUILayout.Button("直接给予", Ui.Button, GUILayout.Width(76f), GUILayout.Height(24f)))
            {
                GiveRecipe(recipe);
            }

            if (GUILayout.Button("载入", Ui.Button, GUILayout.Width(56f), GUILayout.Height(24f)))
            {
                LoadRecipe(recipe);
            }

            if (GUILayout.Button("×", Ui.Button, GUILayout.Width(28f), GUILayout.Height(24f)))
            {
                LiquidCatalog.RemoveRecipe(index);
                _liquidRecipeScroll = Vector2.zero;
            }

            GUILayout.EndHorizontal();
        }

        /// <summary>直接把配方里的容器（装满液体）塞进背包，不用再走「生成 → 左键 → 右键」。</summary>
        private void GiveRecipe(LiquidRecipe recipe)
        {
            if (recipe == null)
            {
                return;
            }

            if (LiquidCatalog.FindContainer(recipe.ContainerId) == null)
            {
                Status("配方里的容器不存在：" + recipe.ContainerId, false);
                return;
            }

            string message;
            bool pickedUp;
            bool ok = GameApi.GiveLiquidContainer(recipe.ContainerId, recipe.Mix, out message, out pickedUp);
            if (!ok)
            {
                Status(message, false);
                return;
            }

            if (pickedUp)
            {
                Status("已给予：" + recipe.Name, true);
            }
            else
            {
                Status("已给予（" + message + "）：" + recipe.Name, false);
            }
        }

        private void DrawLiquidPicker()
        {
            DrawBackRow("选择液体");

            if (_liquidPickIndex < 0 || _liquidPickIndex >= _mix.Count)
            {
                _view = View.Liquids;
                return;
            }

            GUILayout.BeginHorizontal();
            GUILayout.Label("搜索", Ui.Label, GUILayout.Width(36f));
            string search = GUILayout.TextField(_liquidPickSearch, Ui.SearchField, GUILayout.Height(24f));
            if (search != _liquidPickSearch)
            {
                _liquidPickSearch = search;
                _liquidPickPage = 0;
            }

            GUILayout.EndHorizontal();

            List<LiquidOption> filtered = new List<LiquidOption>();
            for (int i = 0; i < LiquidCatalog.Options.Count; i++)
            {
                LiquidOption option = LiquidCatalog.Options[i];
                if (Catalog.Match(_liquidPickSearch, option.Name, option.FullPinyin, option.Initials, option.Id))
                {
                    filtered.Add(option);
                }
            }

            if (filtered.Count == 0)
            {
                GUILayout.Label("没有匹配的液体。", Ui.Small);
                return;
            }

            const int perPage = 45;
            int pages = Mathf.Max(1, (filtered.Count + perPage - 1) / perPage);
            _liquidPickPage = Mathf.Clamp(_liquidPickPage, 0, pages - 1);
            GUILayout.Label("共 " + filtered.Count + " 种，第 " + (_liquidPickPage + 1) + " / " + pages + " 页", Ui.Small);

            _liquidPickScroll = GUILayout.BeginScrollView(_liquidPickScroll, GUILayout.Height(430f));
            int start = _liquidPickPage * perPage;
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

                    LiquidOption option = filtered[index];
                    Color saved = GUI.backgroundColor;
                    GUI.backgroundColor = option.Color;

                    if (GUILayout.Button(option.Name, Ui.Button, GUILayout.Height(34f)))
                    {
                        _mix[_liquidPickIndex].LiquidId = option.Id;
                        GUI.backgroundColor = saved;
                        _view = View.Liquids;
                        return;
                    }

                    GUI.backgroundColor = saved;
                }

                GUILayout.EndHorizontal();
            }

            GUILayout.EndScrollView();

            GUILayout.BeginHorizontal();
            GUI.enabled = _liquidPickPage > 0;
            if (GUILayout.Button("上一页", Ui.Button, GUILayout.Height(26f)))
            {
                _liquidPickPage--;
                _liquidPickScroll = Vector2.zero;
            }

            GUI.enabled = _liquidPickPage < pages - 1;
            if (GUILayout.Button("下一页", Ui.Button, GUILayout.Height(26f)))
            {
                _liquidPickPage++;
                _liquidPickScroll = Vector2.zero;
            }

            GUI.enabled = true;
            if (GUILayout.Button("返回", Ui.Button, GUILayout.Width(80f), GUILayout.Height(26f)))
            {
                _view = View.Liquids;
            }

            GUILayout.EndHorizontal();
        }

        // ───────────────────────── 液体编辑辅助 ─────────────────────────

        private float TotalMix()
        {
            float total = 0f;
            for (int i = 0; i < _mix.Count; i++)
            {
                total += _mix[i].Amount;
            }

            return total;
        }

        private void AddMixEntry(ContainerEntry container)
        {
            float space = container.Capacity - TotalMix();
            if (space <= 0.01f)
            {
                Status("容器已经装满了", false);
                return;
            }

            float amount = Mathf.Min(1f, space);
            string defaultLiquid = LiquidCatalog.FindLiquid("water") != null
                ? "water"
                : (LiquidCatalog.Options.Count > 0 ? LiquidCatalog.Options[0].Id : "water");
            _mix.Add(new LiquidMixEntry { LiquidId = defaultLiquid, Amount = amount });
        }

        private void AdjustMix(int index, float delta, ContainerEntry container)
        {
            if (index < 0 || index >= _mix.Count)
            {
                return;
            }

            LiquidMixEntry entry = _mix[index];
            float others = TotalMix() - entry.Amount;
            float max = Mathf.Max(0f, container.Capacity - others);
            entry.Amount = Mathf.Clamp(entry.Amount + delta, 0f, max);
        }

        private void BeginLiquidPlacement(ContainerEntry container)
        {
            LiquidRecipe pending = new LiquidRecipe
            {
                Name = "自定义",
                ContainerId = container.Id
            };

            for (int i = 0; i < _mix.Count; i++)
            {
                if (_mix[i].Amount <= 0f)
                {
                    continue;
                }

                pending.Mix.Add(new LiquidMixEntry
                {
                    LiquidId = _mix[i].LiquidId,
                    Amount = _mix[i].Amount
                });
            }

            if (pending.Mix.Count == 0)
            {
                Status("没有有效的液体", false);
                return;
            }

            _liquidPending = pending;
            ClosePanel();
            Status("左键放置液体容器，右键结束", true);
        }

        private void SaveCurrentRecipe(ContainerEntry container)
        {
            if (_mix.Count == 0)
            {
                Status("还没有添加液体", false);
                return;
            }

            string name = string.IsNullOrEmpty(_recipeName) ? "配方 " + DateTime.Now.ToString("HHmmss") : _recipeName.Trim();
            LiquidCatalog.AddRecipe(name, container.Id, _mix);
            Status("已保存配方：" + name, true);
        }

        private void LoadRecipe(LiquidRecipe recipe)
        {
            ContainerEntry container = LiquidCatalog.FindContainer(recipe.ContainerId);
            if (container == null)
            {
                Status("配方里的容器不存在：" + recipe.ContainerId, false);
                return;
            }

            _liquidContainerId = container.Id;
            _mix.Clear();

            float capacity = container.Capacity;
            float total = 0f;
            for (int i = 0; i < recipe.Mix.Count; i++)
            {
                float amount = Mathf.Min(recipe.Mix[i].Amount, capacity - total);
                if (amount <= 0f)
                {
                    break;
                }

                _mix.Add(new LiquidMixEntry { LiquidId = recipe.Mix[i].LiquidId, Amount = amount });
                total += amount;
            }

            _recipeName = recipe.Name;
            Status("已载入配方：" + recipe.Name, true);
        }
    }
}
