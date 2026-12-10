using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using UnityEngine;

namespace CasualtiesCheatMenu
{
    /// <summary>
    /// 改键位：只读一个外部文本文件，改完保存就生效，不进菜单。
    /// 这样即使把键改成了打不开菜单的键，也能在游戏外改回来，不会死循环。
    /// 文件：BepInEx\config\CasualtiesCheatMenu\keys.txt
    /// </summary>
    internal static class Keys
    {
        private const float PollInterval = 1f;

        private static string _path;
        private static DateTime _lastWrite;
        private static float _nextPoll;

        internal static string FilePath
        {
            get
            {
                if (_path == null)
                {
                    _path = Path.Combine(Paths.ConfigPath, "CasualtiesCheatMenu", "keys.txt");
                }

                return _path;
            }
        }

        internal static void Init()
        {
            try
            {
                EnsureFile();
                Apply(ReadFile(), silent: true);
                _lastWrite = File.GetLastWriteTimeUtc(FilePath);
                Plugin.Log.LogInfo("按键文件：" + FilePath + "（改完保存即生效，不用重启）");
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("按键文件初始化失败，继续用默认键位：" + e.Message);
            }
        }

        /// <summary>每帧调，最多一秒检查一次文件有没有被改过。</summary>
        internal static void Tick()
        {
            float now = Time.unscaledTime;
            if (now < _nextPoll)
            {
                return;
            }

            _nextPoll = now + PollInterval;

            try
            {
                if (!File.Exists(FilePath))
                {
                    EnsureFile();
                }

                DateTime write = File.GetLastWriteTimeUtc(FilePath);
                if (write == _lastWrite)
                {
                    return;
                }

                _lastWrite = write;
                Apply(ReadFile(), silent: false);
            }
            catch
            {
            }
        }

        private static void EnsureFile()
        {
            if (File.Exists(FilePath))
            {
                return;
            }

            string directory = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(FilePath,
                "# 未知伤亡 作弊菜单 按键设置\n" +
                "# 格式：名字=按键（改完保存，游戏里 1 秒内生效，不用重启）\n" +
                "# 按键写 Unity KeyCode 名字：F8 / LeftShift / Keypad1 / Mouse3 / Alpha1 ...\n" +
                "# 也可以直接写数字 1-9 表示主键盘数字键\n" +
                "# 改坏了或删掉这个文件，会自动回到默认 F8 / F7 / F9 / F6\n" +
                "# 注意 F12 是 Steam 截图键，不要用\n" +
                "\n" +
                "Menu=F8\n" +
                "QuickReload=F7\n" +
                "PressAmmo=F9\n" +
                "Teleport=F6\n");
        }

        /// <summary>读成 名字 → 按键 的字典；同名后者覆盖前者。</summary>
        private static Dictionary<string, KeyCode> ReadFile()
        {
            Dictionary<string, KeyCode> result = new Dictionary<string, KeyCode>(StringComparer.OrdinalIgnoreCase);

            string[] lines = File.ReadAllLines(FilePath);
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0 || line.StartsWith("#") || line.StartsWith("//"))
                {
                    continue;
                }

                int split = line.IndexOf('=');
                if (split <= 0)
                {
                    continue;
                }

                string name = line.Substring(0, split).Trim();
                string raw = line.Substring(split + 1).Trim();
                KeyCode key;
                if (!TryParseKey(raw, out key))
                {
                    Plugin.Log.LogWarning("按键文件第 " + (i + 1) + " 行无法识别：" + raw + "（已忽略）");
                    continue;
                }

                result[name] = key;
            }

            return result;
        }

        private static bool TryParseKey(string raw, out KeyCode key)
        {
            key = KeyCode.None;
            if (string.IsNullOrEmpty(raw))
            {
                return false;
            }

            // 支持直接写 1-9
            if (raw.Length == 1 && raw[0] >= '0' && raw[0] <= '9')
            {
                raw = "Alpha" + raw;
            }

            if (Enum.TryParse(raw, true, out key))
            {
                if (key == KeyCode.F12)
                {
                    Plugin.Log.LogWarning("F12 是 Steam 截图键，已忽略，请换一个键");
                    key = KeyCode.None;
                    return false;
                }

                return key != KeyCode.None;
            }

            return false;
        }

        private static void Apply(Dictionary<string, KeyCode> map, bool silent)
        {
            List<string> changes = new List<string>();

            changes.AddRange(ApplyOne(map, "Menu", "面板", Plugin.ToggleKey));
            changes.AddRange(ApplyOne(map, "QuickReload", "快捷换弹", Plugin.QuickReloadKey));
            changes.AddRange(ApplyOne(map, "PressAmmo", "压子弹", Plugin.PressAmmoKey));
            changes.AddRange(ApplyOne(map, "Teleport", "传送", Plugin.TeleportKey));

            // 重复键提醒（不阻止，可能是故意的）
            Dictionary<KeyCode, string> seen = new Dictionary<KeyCode, string>();
            KeyCode[] keys = { Plugin.ToggleKey.Value, Plugin.QuickReloadKey.Value, Plugin.PressAmmoKey.Value, Plugin.TeleportKey.Value };
            string[] names = { "面板", "快捷换弹", "压子弹", "传送" };
            for (int i = 0; i < keys.Length; i++)
            {
                string other;
                if (seen.TryGetValue(keys[i], out other))
                {
                    Plugin.Log.LogWarning("按键冲突：" + other + " 和 " + names[i] + " 都是 " + keys[i]);
                }
                else
                {
                    seen[keys[i]] = names[i];
                }
            }

            if (!silent)
            {
                Plugin.Log.LogInfo("按键文件已生效：" + (changes.Count > 0 ? string.Join("，", changes.ToArray()) : "无变化")
                                   + "（当前 面板 " + Plugin.ToggleKey.Value
                                   + " / 快捷换弹 " + Plugin.QuickReloadKey.Value
                                   + " / 压子弹 " + Plugin.PressAmmoKey.Value
                                   + " / 传送 " + Plugin.TeleportKey.Value + "）");
            }
        }

        private static List<string> ApplyOne(Dictionary<string, KeyCode> map, string asciiName, string label,
            BepInEx.Configuration.ConfigEntry<KeyCode> entry)
        {
            List<string> changes = new List<string>();

            KeyCode key;
            if (map.TryGetValue(asciiName, out key) && key != entry.Value)
            {
                changes.Add(label + " → " + key);
                entry.Value = key;
            }

            return changes;
        }
    }
}
