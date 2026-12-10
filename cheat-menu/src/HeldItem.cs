using UnityEngine;

namespace CasualtiesCheatMenu
{
    public partial class CheatMenuBehaviour
    {
        private Item _heldItem;
        private float _heldSlider;
        private bool _heldDragging;

        /// <summary>编辑手上物品的耐久（Item.condition，0–1）。</summary>
        private void DrawHeldItemView()
        {
            DrawBackRow("手持物品耐久");

            Body body = GameApi.LocalBody;
            if (body == null)
            {
                GUILayout.Label("还没有进入游戏。", Ui.Small);
                return;
            }

            Item item = null;
            try
            {
                item = body.GetItem(body.handSlot);
            }
            catch
            {
                item = null;
            }

            if (item == null)
            {
                _heldItem = null;
                GUILayout.BeginVertical(Ui.Card);
                GUILayout.Label("手上没有东西。", Ui.Label);
                GUILayout.Label("先把手里的物品切到主手（Q 换手），再回来看。", Ui.Small);
                GUILayout.EndVertical();
                return;
            }

            string name = item.id;
            try
            {
                if (item.Stats != null && !string.IsNullOrEmpty(item.Stats.fullName))
                {
                    name = item.Stats.fullName;
                }
            }
            catch
            {
            }

            float condition = 1f;
            try
            {
                condition = Mathf.Clamp01(item.condition);
            }
            catch
            {
            }

            // 切了物品就把拖动态清掉，避免把上一个物品的数值带过来
            if (_heldItem != item)
            {
                _heldItem = item;
                _heldDragging = false;
                _heldSlider = condition;
            }

            float display = _heldDragging ? _heldSlider : condition;

            GUILayout.BeginVertical(Ui.Card);
            GUILayout.Label(name, Ui.Title);
            GUILayout.Label("ID：" + item.id + "    当前耐久 " + (display * 100f).ToString("0") + "%", Ui.Small);
            GUILayout.Space(4f);

            GUILayout.BeginHorizontal();
            GUILayout.Label("0%", Ui.Small, GUILayout.Width(26f));
            float value = GUILayout.HorizontalSlider(display, 0f, 1f, GUILayout.Height(18f));
            GUILayout.Label("100%", Ui.Small, GUILayout.Width(36f));
            GUILayout.EndHorizontal();

            if (Mathf.Abs(value - display) > 0.001f)
            {
                _heldDragging = true;
                _heldSlider = value;
            }

            // 松手才写入（IMGUI 会吞 MouseUp，所以用按键状态判定）
            if (_heldDragging && !Input.GetMouseButton(0))
            {
                float target = Mathf.Clamp01(_heldSlider);
                _heldDragging = false;

                if (SetHeldCondition(item, target, "把手持物品耐久改成 " + (target * 100f).ToString("0") + "%"))
                {
                    _heldItem = null;
                }
            }

            GUILayout.Space(6f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("修满 100%", Ui.Button, GUILayout.Height(30f)))
            {
                SetHeldCondition(item, 1f, "已把「" + name + "」耐久修满");
            }

            if (GUILayout.Button("设为 50%", Ui.Button, GUILayout.Height(30f)))
            {
                SetHeldCondition(item, 0.5f, "已把「" + name + "」耐久设为 50%");
            }

            if (GUILayout.Button("降到 1%", Ui.Button, GUILayout.Height(30f)))
            {
                SetHeldCondition(item, 0.01f, "已把「" + name + "」耐久降到 1%");
            }

            GUILayout.EndHorizontal();

            GUILayout.Space(4f);
            GUILayout.Label("说明：耐久归零时，游戏会因为「耐久为零销毁」的设定直接把物品删掉，所以这里最低给到 1%，"
                            + "想让它坏掉就用滑条自己拖到 0%。改的是手主手（handSlot）上的那件，切手/换物品后要重新选。", Ui.Small);
            GUILayout.EndVertical();
        }

        private bool SetHeldCondition(Item item, float condition, string label)
        {
            if (item == null)
            {
                return false;
            }

            try
            {
                item.condition = Mathf.Clamp01(condition);
                Status(label + "（" + (condition * 100f).ToString("0") + "%）", true);
                return true;
            }
            catch (System.Exception e)
            {
                Status("修改耐久失败：" + e.Message, false);
                return false;
            }
        }
    }
}
