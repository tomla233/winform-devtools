using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace DevTools.Tools;

/// <summary>工具图标种类。</summary>
public enum ToolIconKind
{
    /// <summary>JSON 格式化（花括号）。</summary>
    Json,

    /// <summary>号码生成器（井号）。</summary>
    Numbers,

    /// <summary>URL 编解码（地球）。</summary>
    Link,

    /// <summary>Cron 表达式（时钟）。</summary>
    Clock,

    /// <summary>文本对比（两栏对比）。</summary>
    Diff,
}

/// <summary>左侧导航图标绘制：统一线宽与颜色，折叠后仅靠图标区分工具。</summary>
public static class ToolIcons
{
    private const float StrokeWidth = 1.6F;
    private const float GlyphSizeRatio = 0.62F;
    private const int InnerPadding = 3;

    /// <summary>在指定矩形内绘制图标。</summary>
    public static void Draw(Graphics graphics, ToolIconKind kind, Rectangle bounds, Color color)
    {
        var previousSmoothing = graphics.SmoothingMode;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        try
        {
            switch (kind)
            {
                case ToolIconKind.Json:
                    DrawGlyph(graphics, "{}", bounds, color);
                    break;
                case ToolIconKind.Numbers:
                    DrawGlyph(graphics, "#", bounds, color);
                    break;
                case ToolIconKind.Link:
                    DrawGlobe(graphics, bounds, color);
                    break;
                case ToolIconKind.Diff:
                    DrawDiff(graphics, bounds, color);
                    break;
                default:
                    DrawClock(graphics, bounds, color);
                    break;
            }
        }
        finally
        {
            graphics.SmoothingMode = previousSmoothing;
        }
    }

    private static void DrawGlyph(Graphics graphics, string text, Rectangle bounds, Color color)
    {
        using var font = new Font("Consolas", bounds.Height * GlyphSizeRatio, FontStyle.Bold, GraphicsUnit.Pixel);
        TextRenderer.DrawText(
            graphics,
            text,
            font,
            bounds,
            color,
            TextFormatFlags.HorizontalCenter
            | TextFormatFlags.VerticalCenter
            | TextFormatFlags.NoPadding
            | TextFormatFlags.NoPrefix);
    }

    private static void DrawGlobe(Graphics graphics, Rectangle bounds, Color color)
    {
        var rect = Inset(bounds);
        using var pen = new Pen(color, StrokeWidth);
        graphics.DrawEllipse(pen, rect);

        var middleY = rect.Top + rect.Height / 2;
        graphics.DrawLine(pen, rect.Left, middleY, rect.Right, middleY);

        var innerWidth = rect.Width / 2;
        graphics.DrawEllipse(
            pen,
            new Rectangle(rect.Left + (rect.Width - innerWidth) / 2, rect.Top, innerWidth, rect.Height));
    }

    private static void DrawClock(Graphics graphics, Rectangle bounds, Color color)
    {
        var rect = Inset(bounds);
        using var pen = new Pen(color, StrokeWidth)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
        };

        graphics.DrawEllipse(pen, rect);

        var centerX = rect.Left + rect.Width / 2;
        var centerY = rect.Top + rect.Height / 2;
        graphics.DrawLine(pen, centerX, centerY, centerX, centerY - rect.Height * 0.28F);
        graphics.DrawLine(pen, centerX, centerY, centerX + rect.Width * 0.24F, centerY);
    }

    private static void DrawDiff(Graphics graphics, Rectangle bounds, Color color)
    {
        var rect = Inset(bounds);
        const int paneGap = 3;
        var paneWidth = (rect.Width - paneGap) / 2;
        using var pen = new Pen(color, StrokeWidth)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
        };

        // 左右两栏各画三条横线，长度不同表示两侧内容存在差异。
        var leftPane = new Rectangle(rect.Left, rect.Top, paneWidth, rect.Height);
        var rightPane = new Rectangle(rect.Right - paneWidth, rect.Top, paneWidth, rect.Height);
        DrawPaneLines(graphics, pen, leftPane, new[] { 1.0F, 0.6F, 0.85F });
        DrawPaneLines(graphics, pen, rightPane, new[] { 1.0F, 1.0F, 0.55F });
    }

    private static void DrawPaneLines(Graphics graphics, Pen pen, Rectangle pane, float[] ratios)
    {
        for (var i = 0; i < ratios.Length; i++)
        {
            var y = pane.Top + (pane.Height - 1) * (i + 1) / (ratios.Length + 1);
            var right = pane.Left + (int)(pane.Width * ratios[i]);
            graphics.DrawLine(pen, pane.Left, y, right, y);
        }
    }

    private static Rectangle Inset(Rectangle bounds) =>
        new Rectangle(
            bounds.Left + InnerPadding,
            bounds.Top + InnerPadding,
            bounds.Width - InnerPadding * 2,
            bounds.Height - InnerPadding * 2);
}
