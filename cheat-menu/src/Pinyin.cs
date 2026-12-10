using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;

namespace CasualtiesCheatMenu
{
    /// <summary>
    /// 汉字 → 拼音（无声调）表。表来自 pinyin-data 的《通用规范汉字表》8105 字，
    /// 作为嵌入资源打进 DLL，不依赖系统组件，也不需要联网。
    /// </summary>
    internal static class Pinyin
    {
        private static Dictionary<char, string> _map;
        private static bool _loaded;
        private static bool _failed;

        internal static void EnsureLoaded()
        {
            if (_loaded || _failed)
            {
                return;
            }

            _loaded = true;

            try
            {
                _map = new Dictionary<char, string>(9000);

                Assembly assembly = Assembly.GetExecutingAssembly();
                using (Stream stream = assembly.GetManifestResourceStream("CasualtiesCheatMenu.pinyin.txt"))
                {
                    if (stream == null)
                    {
                        _failed = true;
                        return;
                    }

                    using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
                    {
                        string line;
                        while ((line = reader.ReadLine()) != null)
                        {
                            ParseLine(line);
                        }
                    }
                }
            }
            catch (Exception e)
            {
                _failed = true;
                _map = null;
                Plugin.Log.LogWarning("拼音表加载失败：" + e.Message);
            }
        }

        private static void ParseLine(string line)
        {
            if (string.IsNullOrEmpty(line) || line[0] == '#')
            {
                return;
            }

            int colon = line.IndexOf(':');
            if (colon <= 2)
            {
                return;
            }

            string code = line.Substring(0, colon).Trim();
            if (!code.StartsWith("U+", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            int codePoint;
            if (!int.TryParse(code.Substring(2), System.Globalization.NumberStyles.HexNumber,
                    System.Globalization.CultureInfo.InvariantCulture, out codePoint))
            {
                return;
            }

            string reading = line.Substring(colon + 1).Trim();
            int comma = reading.IndexOfAny(new[] { ',', '#', '<' });
            if (comma > 0)
            {
                reading = reading.Substring(0, comma);
            }

            reading = Normalize(reading);
            if (reading.Length == 0)
            {
                return;
            }

            char ch = (char)codePoint;
            if (!_map.ContainsKey(ch))
            {
                _map[ch] = reading;
            }
        }

        private static string Normalize(string raw)
        {
            StringBuilder sb = new StringBuilder(raw.Length + 2);
            for (int i = 0; i < raw.Length; i++)
            {
                char c = char.ToLowerInvariant(raw[i]);
                switch (c)
                {
                    case 'ā': case 'á': case 'ǎ': case 'à': c = 'a'; break;
                    case 'ō': case 'ó': case 'ǒ': case 'ò': c = 'o'; break;
                    case 'ē': case 'é': case 'ě': case 'è': c = 'e'; break;
                    case 'ī': case 'í': case 'ǐ': case 'ì': c = 'i'; break;
                    case 'ū': case 'ú': case 'ǔ': case 'ù': c = 'u'; break;
                    case 'ü': case 'ǖ': case 'ǘ': case 'ǚ': case 'ǜ': c = 'v'; break;
                    case 'ń': case 'ň': case 'ǹ': c = 'n'; break;
                    case 'ḿ': c = 'm'; break;
                }

                if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9'))
                {
                    sb.Append(c);
                }
            }

            return sb.ToString();
        }

        /// <summary>整串拼音，例如「水桶」→ shuitong。</summary>
        internal static string ToFull(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            EnsureLoaded();
            StringBuilder sb = new StringBuilder(text.Length * 3);
            for (int i = 0; i < text.Length; i++)
            {
                char c = char.ToLowerInvariant(text[i]);
                if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9'))
                {
                    sb.Append(c);
                    continue;
                }

                string py;
                if (_map != null && _map.TryGetValue(text[i], out py))
                {
                    sb.Append(py);
                }
            }

            return sb.ToString();
        }

        /// <summary>拼音首字母，例如「水桶」→ st。</summary>
        internal static string ToInitials(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            EnsureLoaded();
            StringBuilder sb = new StringBuilder(text.Length);
            for (int i = 0; i < text.Length; i++)
            {
                char c = char.ToLowerInvariant(text[i]);
                if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9'))
                {
                    sb.Append(c);
                    continue;
                }

                string py;
                if (_map != null && _map.TryGetValue(text[i], out py) && py.Length > 0)
                {
                    sb.Append(py[0]);
                }
            }

            return sb.ToString();
        }
    }
}
