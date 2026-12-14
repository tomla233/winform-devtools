using System.Drawing;

namespace DevTools.Tools;

/// <summary>界面统一配色与尺寸常量。</summary>
internal static class UiTheme
{
    /// <summary>强调色（按钮描边、选中态）。</summary>
    public static readonly Color AccentColor = Color.FromArgb(22, 119, 255);

    /// <summary>强调色悬停背景。</summary>
    public static readonly Color AccentHoverColor = Color.FromArgb(242, 247, 255);

    /// <summary>强调色按下背景。</summary>
    public static readonly Color AccentPressedColor = Color.FromArgb(230, 240, 255);

    /// <summary>危险操作色（清空等）。</summary>
    public static readonly Color DangerColor = Color.FromArgb(217, 48, 38);

    /// <summary>常规分隔线 / 浅边框色。</summary>
    public static readonly Color BorderColor = Color.FromArgb(228, 231, 237);

    /// <summary>正文文字色。</summary>
    public static readonly Color TextColor = Color.FromArgb(48, 49, 51);

    /// <summary>浅色面板底色（表头、工具栏）。</summary>
    public static readonly Color PanelBackColor = Color.FromArgb(250, 251, 252);

    /// <summary>次要文字色。</summary>
    public static readonly Color MutedTextColor = Color.FromArgb(120, 128, 140);
}
