using System.Collections.Generic;
using UnityEngine;

namespace CasualtiesCheatMenu
{
    public partial class CheatMenuBehaviour
    {
        private Vector2 _limbScroll;

        /// <summary>肢体控制：逐条肢体的皮肤/肌肉/出血/疼痛，骨折脱臼夹板，断肢接回，单肢假肢。</summary>
        private void DrawLimbView()
        {
            DrawBackRow("肢体控制");

            Body body = CurrentTarget != null ? CurrentTarget.Body : null;
            if (body == null || body.limbs == null)
            {
                GUILayout.Label("还没有进入游戏。", Ui.Small);
                return;
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("全部修好", Ui.Button, GUILayout.Height(30f)))
            {
                int fixedCount = 0;
                for (int i = 0; i < body.limbs.Length; i++)
                {
                    if (FixLimb(body.limbs[i]))
                    {
                        fixedCount++;
                    }
                }

                Status("已修好 " + fixedCount + " 条肢体", true);
            }

            if (GUILayout.Button("全部接回", Ui.Button, GUILayout.Height(30f)))
            {
                for (int i = 0; i < body.limbs.Length; i++)
                {
                    Limb limb = body.limbs[i];
                    if (limb != null && limb.dismembered)
                    {
                        try
                        {
                            limb.Reattach();
                        }
                        catch
                        {
                        }
                    }
                }

                Status("已把所有断肢接回", true);
            }

            GUILayout.Label("改动立即生效（服务端权威，客机请让房主改）", Ui.Small);
            GUILayout.EndHorizontal();

            GUILayout.Space(4f);
            _limbScroll = GUILayout.BeginScrollView(_limbScroll, GUILayout.Height(520f));

            for (int i = 0; i < body.limbs.Length; i++)
            {
                Limb limb = body.limbs[i];
                if (limb == null)
                {
                    continue;
                }

                DrawLimbCard(limb);
            }

            GUILayout.EndScrollView();
        }

        private void DrawLimbCard(Limb limb)
        {
            string name = !string.IsNullOrEmpty(limb.shortName) ? limb.shortName : limb.name;
            if (limb.isHead)
            {
                name += "（头）";
            }
            else if (limb.isAbdomen)
            {
                name += "（腹）";
            }
            else if (limb.isVital)
            {
                name += "（要害）";
            }

            GUILayout.BeginVertical(Ui.Card);

            GUILayout.BeginHorizontal();
            GUILayout.Label(name, Ui.Label, GUILayout.Width(140f));
            GUILayout.Label("皮肤 " + limb.skinHealth.ToString("0") + "%", Ui.Small, GUILayout.Width(90f));
            GUILayout.Label("肌肉 " + limb.muscleHealth.ToString("0") + "%", Ui.Small, GUILayout.Width(90f));
            GUILayout.Label("出血 " + limb.bleedAmount.ToString("0.#"), Ui.Small, GUILayout.Width(80f));

            if (limb.dismembered)
            {
                GUILayout.Label("已断", Ui.Small, GUILayout.Width(40f));
            }
            else if (limb.broken)
            {
                GUILayout.Label("骨折", Ui.Small, GUILayout.Width(40f));
            }

            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label("皮肤", Ui.Label, GUILayout.Width(36f));
            float skin = GUILayout.HorizontalSlider(limb.skinHealth, 0f, 100f, GUILayout.Height(16f));
            if (Mathf.Abs(skin - limb.skinHealth) > 0.5f)
            {
                limb.skinHealth = Mathf.Clamp(skin, 0f, 100f);
            }

            GUILayout.Label("肌肉", Ui.Label, GUILayout.Width(36f));
            float muscle = GUILayout.HorizontalSlider(limb.muscleHealth, 0f, 100f, GUILayout.Height(16f));
            if (Mathf.Abs(muscle - limb.muscleHealth) > 0.5f)
            {
                limb.muscleHealth = Mathf.Clamp(muscle, 0f, 100f);
            }

            GUILayout.Label("出血", Ui.Label, GUILayout.Width(36f));
            float bleed = GUILayout.HorizontalSlider(limb.bleedAmount, 0f, 20f, GUILayout.Height(16f));
            if (Mathf.Abs(bleed - limb.bleedAmount) > 0.05f)
            {
                // 游戏每帧把 bleedAmount 夹到 (100 - skinHealth)，皮肤满血时出血只能是 0，
                // 所以给出血时先把皮肤降下来，否则刚写就被夹回去
                if (bleed > 0.05f && limb.skinHealth > 100f - bleed)
                {
                    limb.skinHealth = Mathf.Max(0f, 100f - bleed);
                }

                limb.bleedAmount = Mathf.Clamp(bleed, 0f, Mathf.Max(0f, 100f - limb.skinHealth));
            }

            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("修好这条", Ui.Button, GUILayout.Width(90f), GUILayout.Height(24f)))
            {
                if (FixLimb(limb))
                {
                    Status("已修好：" + name, true);
                }
            }

            if (GUILayout.Button(limb.broken ? "骨折 ✓" : "骨折", limb.broken ? Ui.ButtonActive : Ui.Button,
                    GUILayout.Width(70f), GUILayout.Height(24f)))
            {
                // 直接写 broken 会被每帧的愈合判定清掉（timer 为 0 就算好了），必须连 timer 一起设
                if (limb.broken)
                {
                    limb.MendBone();
                    limb.boneHealTimer = 0f;
                }
                else
                {
                    limb.broken = true;
                    limb.boneHealTimer = 100f;
                    limb.pain += 40f;
                }
            }

            if (GUILayout.Button(limb.dislocated ? "脱臼 ✓" : "脱臼", limb.dislocated ? Ui.ButtonActive : Ui.Button,
                    GUILayout.Width(70f), GUILayout.Height(24f)))
            {
                if (limb.dislocated)
                {
                    limb.UnDislocate();
                    limb.dislocationTimer = 0f;
                }
                else
                {
                    limb.dislocated = true;
                    limb.dislocationTimer = 100f;
                    limb.pain += 30f;
                }
            }

            if (GUILayout.Button(limb.splinted ? "夹板 ✓" : "夹板", limb.splinted ? Ui.ButtonActive : Ui.Button,
                    GUILayout.Width(70f), GUILayout.Height(24f)))
            {
                limb.splinted = !limb.splinted;
            }

            if (GUILayout.Button(limb.dismembered ? "接回" : "断肢", Ui.Button, GUILayout.Width(60f), GUILayout.Height(24f)))
            {
                try
                {
                    if (limb.dismembered)
                    {
                        limb.Reattach();
                    }
                    else
                    {
                        limb.Dismember();
                    }
                }
                catch (System.Exception e)
                {
                    Status("断肢操作失败：" + e.Message, false);
                }
            }

            if (GUILayout.Button(limb.prostheticInfo.hasProsthetic ? "摘假肢" : "装 PEO", Ui.Button,
                    GUILayout.Width(76f), GUILayout.Height(24f)))
            {
                if (limb.prostheticInfo.hasProsthetic)
                {
                    limb.prostheticInfo.hasProsthetic = false;
                    Status("已摘除假肢（外观贴图可能还留着，重新进图会恢复）", true);
                }
                else if (GameApi.EquipProsthetic(limb))
                {
                    Status("已装 PEO 假肢：" + name, true);
                }
                else
                {
                    Status("装假肢失败", false);
                }
            }

            GUILayout.Label("弹片 " + limb.shrapnel + "   感染 " + limb.infectionAmount.ToString("0") + "%"
                            + (limb.infected ? "（已感染）" : string.Empty), Ui.Small);
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
        }

        private static bool FixLimb(Limb limb)
        {
            if (limb == null)
            {
                return false;
            }

            try
            {
                limb.skinHealth = 100f;
                limb.muscleHealth = 100f;
                limb.bleedAmount = 0f;
                limb.pain = 0f;
                limb.broken = false;
                limb.dislocated = false;
                limb.splinted = false;
                limb.infected = false;
                limb.infectionAmount = 0f;
                limb.shrapnel = 0;
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}
