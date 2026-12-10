using UnityEngine;

namespace CasualtiesCheatMenu
{
    public partial class CheatMenuBehaviour
    {
        private int _ammoMode;       // 0 = 弹带，1 = 弹匣
        private int _ammoTypeIndex;  // 0 手枪 / 1 步枪 / 2 霰弹
        private int _ammoAmount = 20;

        private void DrawAmmoFillView()
        {
            DrawBackRow("一件填弹");

            Body body = CurrentTarget != null ? CurrentTarget.Body : null;
            if (body == null)
            {
                GUILayout.Label("还没有进入游戏。", Ui.Small);
                return;
            }

            GUILayout.Label("弹带模式：往子弹带里塞单发子弹；弹匣模式：优先填子弹最多的弹匣（含背包/容器里的）。", Ui.Small);
            GUILayout.Space(4f);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("弹带模式", _ammoMode == 0 ? Ui.ButtonActive : Ui.Button, GUILayout.Height(30f)))
            {
                _ammoMode = 0;
            }

            if (GUILayout.Button("弹匣模式", _ammoMode == 1 ? Ui.ButtonActive : Ui.Button, GUILayout.Height(30f)))
            {
                _ammoMode = 1;
            }

            GUILayout.EndHorizontal();

            GUILayout.Space(4f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("手枪 9mm", _ammoTypeIndex == 0 ? Ui.ButtonActive : Ui.Button, GUILayout.Height(28f)))
            {
                _ammoTypeIndex = 0;
            }

            if (GUILayout.Button("步枪 5.56", _ammoTypeIndex == 1 ? Ui.ButtonActive : Ui.Button, GUILayout.Height(28f)))
            {
                _ammoTypeIndex = 1;
            }

            if (GUILayout.Button("霰弹 12G", _ammoTypeIndex == 2 ? Ui.ButtonActive : Ui.Button, GUILayout.Height(28f)))
            {
                _ammoTypeIndex = 2;
            }

            GUILayout.EndHorizontal();

            GUILayout.Space(6f);
            GUILayout.BeginHorizontal();
            GUILayout.Label("数量", Ui.Label, GUILayout.Width(40f));
            int amount = Mathf.RoundToInt(GUILayout.HorizontalSlider(_ammoAmount, 1f, 100f, GUILayout.Height(18f)));
            if (amount != _ammoAmount)
            {
                _ammoAmount = amount;
            }

            GUILayout.Label(_ammoAmount.ToString(), Ui.Label, GUILayout.Width(44f));
            GUILayout.EndHorizontal();

            GUILayout.Space(6f);
            if (GUILayout.Button("确定填充", Ui.Button, GUILayout.Height(36f)))
            {
                GunScript.AmmoType type = (GunScript.AmmoType)_ammoTypeIndex;
                int filled = _ammoMode == 0
                    ? GameApi.FillBandolier(body, type, _ammoAmount)
                    : GameApi.FillMagazines(body, type, _ammoAmount);

                if (filled > 0)
                {
                    Status("已填充 " + filled + " 发", true);
                }
                else
                {
                    Status("没有可填充的" + (_ammoMode == 0 ? "子弹带" : "弹匣") + "（需要先带在身上）", false);
                }
            }
        }
    }
}
