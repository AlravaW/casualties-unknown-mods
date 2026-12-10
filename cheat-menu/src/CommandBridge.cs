using System;
using System.Globalization;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesCheatMenu
{
    /// <summary>
    /// 客机作弊桥接：客户端把操作发成一条管理员命令，由主机执行。
    /// 命令名 ccm，格式：ccm &lt;op&gt; [参数...]
    /// </summary>
    [HarmonyPatch(typeof(ConsoleScript), "RegisterAllCommands")]
    internal static class PatchRegisterCommands
    {
        private static void Postfix()
        {
            CommandBridge.Register();
        }
    }

    internal static class CommandBridge
    {
        internal const string CommandName = "ccm";

        internal static void Register()
        {
            try
            {
                for (int i = 0; i < ConsoleScript.Commands.Count; i++)
                {
                    if (ConsoleScript.Commands[i] != null && ConsoleScript.Commands[i].name == CommandName)
                    {
                        return;
                    }
                }

                ConsoleScript.Commands.Add(new Command(
                    CommandName,
                    "Cheat panel remote bridge.",
                    new Command.Action(Handle),
                    null));

                Plugin.Log.LogInfo("已注册客机作弊桥接命令 /" + CommandName);
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("注册 " + CommandName + " 失败：" + e.Message);
            }
        }

        private static void Handle(string[] args)
        {
            try
            {
                if (args == null || args.Length < 2)
                {
                    return;
                }

                // 命令由谁发起就作用到谁身上；主机自己执行时就是本地玩家
                Body body = Mp.GetCommandCallerBody();
                if (body == null)
                {
                    body = GameApi.LocalBody;
                }

                if (body == null)
                {
                    return;
                }

                string op = args[1].ToLowerInvariant();

                switch (op)
                {
                    case "heal":
                        GameApi.Heal(body);
                        break;

                    case "feed":
                        GameApi.Feed(body);
                        break;

                    case "prosthetics":
                        GameApi.EquipAllProsthetics(body);
                        break;

                    case "state":
                        if (args.Length >= 4)
                        {
                            float value;
                            if (float.TryParse(args[3], NumberStyles.Float, CultureInfo.InvariantCulture, out value))
                            {
                                StateDef state = FindState(args[2]);
                                if (state != null)
                                {
                                    state.Set(body, value);
                                }
                            }
                        }

                        break;

                    case "skill":
                        if (args.Length >= 4)
                        {
                            int index;
                            int value;
                            if (int.TryParse(args[2], out index) && int.TryParse(args[3], out value))
                            {
                                GameApi.SetSkill(body, index, value);
                            }
                        }

                        break;

                    case "give":
                        if (args.Length >= 3)
                        {
                            float cond = 1f;
                            if (args.Length >= 4)
                            {
                                float.TryParse(args[3], NumberStyles.Float, CultureInfo.InvariantCulture, out cond);
                            }

                            GameApi.GiveItem(body, args[2], cond);
                        }

                        break;

                    case "spawn":
                        if (args.Length >= 5)
                        {
                            float x;
                            float y;
                            if (float.TryParse(args[3], NumberStyles.Float, CultureInfo.InvariantCulture, out x)
                                && float.TryParse(args[4], NumberStyles.Float, CultureInfo.InvariantCulture, out y))
                            {
                                GameApi.SpawnEntity(new Vector2(x, y), args[2]);
                            }
                        }

                        break;
                }

                Plugin.Log.LogInfo("ccm 执行：" + string.Join(" ", args) + " → " + (body.name ?? "?"));
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("ccm 执行失败：" + e.Message);
            }
        }

        private static StateDef FindState(string name)
        {
            System.Collections.Generic.List<StateDef> states = GameApi.States();
            for (int i = 0; i < states.Count; i++)
            {
                if (states[i].Name == name)
                {
                    return states[i];
                }
            }

            return null;
        }
    }
}
