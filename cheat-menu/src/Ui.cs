using UnityEngine;

namespace CasualtiesCheatMenu
{
    internal enum UiTheme
    {
        Dark,
        Light
    }

    /// <summary>
    /// 面板视觉样式（全部程序化生成纹理，不依赖游戏资源、不读外部贴图）。
    /// 两套主题：
    ///  · 深色：石墨底 + 金色强调，正文白色
    ///  · 浅色：米黄底 + 低饱和红强调，正文黑色
    /// 换主题只需 Ui.SetTheme(...)，下次绘制会自动重建所有样式。
    /// </summary>
    internal static class Ui
    {
        internal static Font Font;

        internal static GUIStyle Window;
        internal static GUIStyle Shadow;
        internal static GUIStyle Header;
        internal static GUIStyle HeaderLine;
        internal static GUIStyle Title;
        internal static GUIStyle TitleSub;
        internal static GUIStyle SectionLabel;
        internal static GUIStyle AccentBar;
        internal static GUIStyle Label;
        internal static GUIStyle Small;
        internal static GUIStyle Tiny;
        internal static GUIStyle Button;
        internal static GUIStyle ButtonQuiet;
        internal static GUIStyle ButtonPrimary;
        internal static GUIStyle ButtonActive;
        internal static GUIStyle Card;
        internal static GUIStyle CardAlt;
        internal static GUIStyle SearchField;
        internal static GUIStyle Separator;
        internal static GUIStyle StatusGood;
        internal static GUIStyle StatusBad;
        internal static GUIStyle ScrollThumb;
        internal static GUIStyle ScrollTrack;

        // 调色板（随主题变化，其它文件会读这些颜色）
        internal static Color Accent = new Color(0.914f, 0.769f, 0.416f);
        internal static Color AccentSoft = new Color(0.965f, 0.855f, 0.612f);
        internal static Color Ink = new Color(0.086f, 0.090f, 0.106f);
        internal static Color Text = new Color(0.925f, 0.933f, 0.949f);
        internal static Color Dim = new Color(0.596f, 0.635f, 0.686f);
        internal static Color Good = new Color(0.478f, 0.820f, 0.549f);
        internal static Color Bad = new Color(0.937f, 0.541f, 0.565f);

        internal static UiTheme Theme = UiTheme.Dark;

        /// <summary>样式版本号：换主题会 +1，外部缓存了样式的地方据此失效重建。</summary>
        internal static int Version { get; private set; }

        private static bool _ready;
        private static UiTheme _built;

        internal static bool IsLight
        {
            get { return Theme == UiTheme.Light; }
        }

        internal static void SetTheme(UiTheme theme)
        {
            if (Theme == theme && _ready)
            {
                return;
            }

            Theme = theme;
            _ready = false;
        }

        internal static void SetTheme(string name)
        {
            SetTheme(string.Equals(name, "light", System.StringComparison.OrdinalIgnoreCase)
                ? UiTheme.Light
                : UiTheme.Dark);
        }

        internal static string ThemeName
        {
            get { return IsLight ? "light" : "dark"; }
        }

        internal static void ToggleTheme()
        {
            SetTheme(IsLight ? UiTheme.Dark : UiTheme.Light);
        }

        internal static void EnsureStyles()
        {
            if (_ready && _built == Theme)
            {
                return;
            }

            _ready = true;
            _built = Theme;
            Version++;

            Font = Font.CreateDynamicFontFromOSFont(
                new[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "SimSun", "Arial" }, 15);
            if (Font == null)
            {
                Font = GUI.skin.font;
            }

            Color bgOuter;
            Color bgCard;
            Color bgCardAlt;
            Color border;
            Color borderHot;
            Color btnBase;
            Color btnHover;
            Color btnDown;
            Color fieldBase;
            Color headerTop;
            Color headerBottom;
            Color sectionColor;

            if (IsLight)
            {
                // 米黄主色 + 低饱和红副色 + 黑字
                bgOuter = new Color(0.965f, 0.937f, 0.863f, 0.99f);
                bgCard = new Color(0.988f, 0.969f, 0.914f, 0.99f);
                bgCardAlt = new Color(0.953f, 0.922f, 0.835f, 0.99f);
                border = new Color(0.827f, 0.765f, 0.612f);
                borderHot = new Color(0.690f, 0.376f, 0.353f);
                btnBase = new Color(0.945f, 0.906f, 0.808f);
                btnHover = new Color(0.906f, 0.855f, 0.722f);
                btnDown = new Color(0.863f, 0.796f, 0.627f);
                fieldBase = new Color(1f, 0.988f, 0.941f);
                headerTop = new Color(0.937f, 0.894f, 0.788f);
                headerBottom = new Color(0.973f, 0.949f, 0.882f);

                Accent = new Color(0.690f, 0.376f, 0.353f);
                AccentSoft = new Color(0.769f, 0.471f, 0.435f);
                Ink = new Color(1f, 0.976f, 0.925f);
                Text = new Color(0.118f, 0.106f, 0.078f);
                Dim = new Color(0.427f, 0.384f, 0.298f);
                Good = new Color(0.231f, 0.478f, 0.302f);
                Bad = new Color(0.651f, 0.239f, 0.208f);
                sectionColor = new Color(0.545f, 0.286f, 0.259f);
            }
            else
            {
                bgOuter = new Color(0.067f, 0.075f, 0.090f, 0.97f);
                bgCard = new Color(0.102f, 0.114f, 0.137f, 0.96f);
                bgCardAlt = new Color(0.125f, 0.137f, 0.161f, 0.96f);
                border = new Color(0.216f, 0.239f, 0.275f);
                borderHot = new Color(0.353f, 0.388f, 0.443f);
                btnBase = new Color(0.141f, 0.157f, 0.184f);
                btnHover = new Color(0.180f, 0.200f, 0.235f);
                btnDown = new Color(0.227f, 0.251f, 0.294f);
                fieldBase = new Color(0.055f, 0.063f, 0.078f);
                headerTop = new Color(0.125f, 0.141f, 0.169f);
                headerBottom = new Color(0.071f, 0.078f, 0.094f);

                Accent = new Color(0.914f, 0.769f, 0.416f);
                AccentSoft = new Color(0.965f, 0.855f, 0.612f);
                Ink = new Color(0.086f, 0.090f, 0.106f);
                Text = new Color(0.925f, 0.933f, 0.949f);
                Dim = new Color(0.596f, 0.635f, 0.686f);
                Good = new Color(0.478f, 0.820f, 0.549f);
                Bad = new Color(0.937f, 0.541f, 0.565f);
                sectionColor = new Color(0.851f, 0.753f, 0.494f);
            }

            Window = Box(bgOuter, border, 0, 0);
            Window.padding = new RectOffset(0, 0, 0, 0);

            Shadow = Box(IsLight ? new Color(0.35f, 0.30f, 0.22f, 0.30f) : new Color(0f, 0f, 0f, 0.42f),
                new Color(0f, 0f, 0f, 0f), 0, 0);

            Header = new GUIStyle(GUI.skin.box);
            Header.normal.background = VerticalGradient(headerTop, headerBottom, 24);

            HeaderLine = new GUIStyle(GUI.skin.box);
            HeaderLine.normal.background = MakeTexture(Accent);

            AccentBar = new GUIStyle(GUI.skin.box);
            AccentBar.normal.background = MakeTexture(Accent);

            Title = Text_(18, FontStyle.Bold, Accent);
            TitleSub = Text_(13, FontStyle.Normal, Dim);
            SectionLabel = Text_(12, FontStyle.Bold, sectionColor);
            Label = Text_(14, FontStyle.Normal, Text);

            Small = Text_(12, FontStyle.Normal, Dim);
            Small.wordWrap = true;

            Tiny = Text_(11, FontStyle.Normal, Dim);
            Tiny.wordWrap = true;

            Button = Box(btnBase, border, 10, 5);
            Button.hover.background = BoxTexture(btnHover, borderHot);
            Button.active.background = BoxTexture(btnDown, Accent);
            Button.font = Font;
            Button.fontSize = 14;
            Button.normal.textColor = Text;
            Button.hover.textColor = Text;
            Button.active.textColor = Text;
            Button.alignment = TextAnchor.MiddleCenter;

            ButtonQuiet = new GUIStyle(Button);
            ButtonQuiet.normal.background = BoxTexture(IsLight ? bgCardAlt : new Color(0.086f, 0.095f, 0.110f, 0.90f), border);
            ButtonQuiet.hover.background = BoxTexture(btnHover, Accent);

            ButtonPrimary = new GUIStyle(Button);
            ButtonPrimary.normal.background = BoxTexture(
                IsLight ? new Color(0.882f, 0.792f, 0.639f) : new Color(0.157f, 0.133f, 0.078f),
                IsLight ? new Color(0.639f, 0.290f, 0.267f) : new Color(0.435f, 0.369f, 0.204f));
            ButtonPrimary.hover.background = BoxTexture(
                IsLight ? new Color(0.910f, 0.831f, 0.694f) : new Color(0.204f, 0.173f, 0.098f),
                Accent);
            ButtonPrimary.normal.textColor = IsLight ? new Color(0.365f, 0.176f, 0.157f) : AccentSoft;
            ButtonPrimary.hover.textColor = ButtonPrimary.normal.textColor;

            ButtonActive = new GUIStyle(Button);
            ButtonActive.normal.background = BoxTexture(Accent, AccentSoft);
            ButtonActive.hover.background = BoxTexture(AccentSoft, AccentSoft);
            ButtonActive.active.background = BoxTexture(AccentSoft, AccentSoft);
            ButtonActive.normal.textColor = Ink;
            ButtonActive.hover.textColor = Ink;
            ButtonActive.active.textColor = Ink;

            Card = Box(bgCard, border, 10, 8);
            CardAlt = Box(bgCardAlt, border, 10, 8);

            SearchField = Box(fieldBase, border, 8, 4);
            SearchField.font = Font;
            SearchField.fontSize = 14;
            SearchField.normal.textColor = Text;
            SearchField.hover.textColor = Text;
            SearchField.focused.textColor = Text;
            SearchField.focused.background = BoxTexture(fieldBase, borderHot);
            SearchField.padding = new RectOffset(8, 8, 4, 4);
            SearchField.alignment = TextAnchor.MiddleLeft;

            Separator = new GUIStyle(GUI.skin.box);
            Separator.normal.background = MakeTexture(IsLight
                ? new Color(0.855f, 0.804f, 0.671f)
                : new Color(0.184f, 0.204f, 0.239f));

            StatusGood = StatusPill(
                IsLight ? new Color(0.855f, 0.925f, 0.855f, 0.98f) : new Color(0.094f, 0.157f, 0.110f, 0.95f),
                IsLight ? new Color(0.545f, 0.729f, 0.576f) : new Color(0.196f, 0.345f, 0.227f),
                Good);
            StatusBad = StatusPill(
                IsLight ? new Color(0.973f, 0.871f, 0.855f, 0.98f) : new Color(0.180f, 0.102f, 0.110f, 0.95f),
                IsLight ? new Color(0.784f, 0.541f, 0.510f) : new Color(0.353f, 0.196f, 0.204f),
                Bad);

            ScrollTrack = new GUIStyle(GUI.skin.verticalScrollbar);
            ScrollTrack.normal.background = MakeTexture(IsLight
                ? new Color(0.914f, 0.878f, 0.773f, 0.95f)
                : new Color(0.078f, 0.086f, 0.102f, 0.90f));
            ScrollThumb = new GUIStyle(GUI.skin.verticalScrollbarThumb);
            ScrollThumb.normal.background = MakeTexture(IsLight
                ? new Color(0.788f, 0.733f, 0.588f)
                : new Color(0.259f, 0.286f, 0.333f));
            ScrollThumb.hover.background = MakeTexture(IsLight
                ? new Color(0.729f, 0.639f, 0.475f)
                : new Color(0.376f, 0.325f, 0.180f));
            ScrollThumb.active.background = MakeTexture(Accent);

            GUI.skin.verticalScrollbar = ScrollTrack;
            GUI.skin.verticalScrollbarThumb = ScrollThumb;

            // 让还走默认皮肤的地方（滑条、默认 Toggle 的文字）也跟着主题走
            GUI.skin.label.normal.textColor = Text;
            GUI.skin.box.normal.textColor = Text;
            GUI.skin.button.normal.textColor = Text;
            GUI.skin.button.hover.textColor = Text;
            GUI.skin.toggle.normal.textColor = Text;
            GUI.skin.toggle.hover.textColor = Text;
            GUI.skin.toggle.onNormal.textColor = Text;
            GUI.skin.toggle.onHover.textColor = Text;
            GUI.skin.textField.normal.textColor = Text;
            GUI.skin.textField.focused.textColor = Text;
        }

        private static GUIStyle Text_(int size, FontStyle style, Color color)
        {
            GUIStyle text = new GUIStyle(GUI.skin.label);
            text.font = Font;
            text.fontSize = size;
            text.fontStyle = style;
            text.normal.textColor = color;
            text.padding = new RectOffset(0, 0, 2, 2);
            return text;
        }

        private static GUIStyle Box(Color fill, Color border, int padX, int padY)
        {
            GUIStyle box = new GUIStyle(GUI.skin.box);
            box.normal.background = BoxTexture(fill, border);
            box.border = new RectOffset(1, 1, 1, 1);
            box.padding = new RectOffset(padX, padX, padY, padY);
            return box;
        }

        private static GUIStyle StatusPill(Color fill, Color border, Color textColor)
        {
            GUIStyle pill = Box(fill, border, 10, 5);
            pill.font = Font;
            pill.fontSize = 13;
            pill.alignment = TextAnchor.MiddleLeft;
            pill.padding = new RectOffset(10, 10, 5, 5);
            pill.normal.textColor = textColor;
            return pill;
        }

        // ───────────────────────── 纹理 ─────────────────────────

        /// <summary>带 1px 描边的可拉伸底图（9 宫格）。</summary>
        internal static Texture2D BoxTexture(Color fill, Color border)
        {
            Texture2D texture = new Texture2D(3, 3, TextureFormat.RGBA32, false);
            Color[] pixels = new Color[9];
            for (int i = 0; i < 9; i++)
            {
                pixels[i] = fill;
            }

            pixels[0] = border;
            pixels[1] = border;
            pixels[2] = border;
            pixels[3] = border;
            pixels[5] = border;
            pixels[6] = border;
            pixels[7] = border;
            pixels[8] = border;

            texture.SetPixels(pixels);
            texture.Apply();
            texture.hideFlags = HideFlags.HideAndDontSave;
            return texture;
        }

        internal static Texture2D VerticalGradient(Color top, Color bottom, int height)
        {
            if (height < 2)
            {
                height = 2;
            }

            Texture2D texture = new Texture2D(1, height, TextureFormat.RGBA32, false);
            Color[] pixels = new Color[height];
            for (int i = 0; i < height; i++)
            {
                pixels[i] = Color.Lerp(top, bottom, (float)i / (height - 1));
            }

            texture.SetPixels(pixels);
            texture.Apply();
            texture.hideFlags = HideFlags.HideAndDontSave;
            return texture;
        }

        internal static Texture2D MakeTexture(Color color)
        {
            Texture2D texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            texture.SetPixels(new[] { color, color, color, color });
            texture.Apply();
            texture.hideFlags = HideFlags.HideAndDontSave;
            return texture;
        }

        // ───────────────────────── 排版小工具 ─────────────────────────

        internal static void ApplySkinFont()
        {
            if (Font != null)
            {
                GUI.skin.font = Font;
            }
        }

        /// <summary>分区标题：左侧强调色小竖条 + 标签。</summary>
        internal static void Section(string title)
        {
            GUILayout.Space(2f);
            GUILayout.BeginHorizontal();
            GUILayout.Box(GUIContent.none, AccentBar, GUILayout.Width(3f), GUILayout.Height(13f));
            GUILayout.Space(6f);
            GUILayout.Label(title, SectionLabel, GUILayout.Height(16f));
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
        }

        internal static void Line(float height)
        {
            GUILayout.Box(GUIContent.none, Separator, GUILayout.Height(height), GUILayout.ExpandWidth(true));
        }
    }
}
