using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace DevTools.Tools;

/// <summary>窗体级浮层提示：圆角深色底 + 白色粗体文字，始终置顶显示，避免被页面控件遮挡。</summary>
public sealed class ToastOverlay : Control
{
    private const int DisplayDurationMs = 1000;
    private const int CornerRadius = 8;
    private const int HorizontalPadding = 18;
    private const int VerticalPadding = 10;
    private const int IconWidth = 18;
    private const int MaxWidthPercent = 80;
    private const int MinWidth = 200;
    private const int BorderWidth = 1;

    private static readonly Color SuccessBackColor = Color.FromArgb(43, 164, 113);
    private static readonly Color ErrorBackColor = Color.FromArgb(217, 48, 38);
    private static readonly Color BorderColor = Color.FromArgb(255, 255, 255);

    private readonly Timer _timer = new Timer { Interval = DisplayDurationMs };

    private string _message = string.Empty;
    private bool _success = true;

    public ToastOverlay()
    {
        SetStyle(
            ControlStyles.UserPaint
            | ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw,
            true);
        SetStyle(ControlStyles.Selectable, false);

        Font = new Font("Microsoft YaHei UI", 10F, FontStyle.Bold);
        BackColor = SystemColors.Control;
        Visible = false;
        TabStop = false;

        _timer.Tick += (_, _) =>
        {
            _timer.Stop();
            Visible = false;
        };
    }

    /// <summary>显示提示文本，并按窗体宽度自适应大小。</summary>
    public void ShowMessage(string message, bool success, int availableWidth)
    {
        _message = message;
        _success = success;

        var textSize = TextRenderer.MeasureText(message, Font);
        var maxWidth = Math.Max(MinWidth, availableWidth * MaxWidthPercent / 100);
        var width = Math.Min(maxWidth, textSize.Width + HorizontalPadding * 2 + IconWidth);
        var height = textSize.Height + VerticalPadding * 2;

        Size = new Size(width, height);
        Visible = true;
        BringToFront();
        Invalidate();

        _timer.Stop();
        _timer.Start();
    }

    /// <summary>立即隐藏提示。</summary>
    public void HideToast()
    {
        _timer.Stop();
        Visible = false;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);

        // 先铺父容器背景色，避免圆角外的像素残留旧内容。
        using (var parentBrush = new SolidBrush(Parent?.BackColor ?? Color.White))
        {
            e.Graphics.FillRectangle(parentBrush, ClientRectangle);
        }

        var bounds = new Rectangle(0, 0, Width - 1, Height - 1);
        using var background = new SolidBrush(_success ? SuccessBackColor : ErrorBackColor);
        using var border = new Pen(BorderColor, BorderWidth);
        using var path = CreateRoundPath(bounds, CornerRadius);

        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.FillPath(background, path);
        e.Graphics.DrawPath(border, path);

        var icon = _success ? "✓" : "!";
        var iconRect = new Rectangle(HorizontalPadding - 4, 0, IconWidth, Height);
        TextRenderer.DrawText(
            e.Graphics,
            icon,
            Font,
            iconRect,
            Color.White,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

        var textRect = new Rectangle(
            iconRect.Right,
            0,
            Width - iconRect.Right - HorizontalPadding,
            Height);
        TextRenderer.DrawText(
            e.Graphics,
            _message,
            Font,
            textRect,
            Color.White,
            TextFormatFlags.Left
            | TextFormatFlags.VerticalCenter
            | TextFormatFlags.EndEllipsis
            | TextFormatFlags.NoPadding
            | TextFormatFlags.NoPrefix);
    }

    private static GraphicsPath CreateRoundPath(Rectangle bounds, int radius)
    {
        var diameter = radius * 2;
        var path = new GraphicsPath();
        path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _timer.Dispose();
        }

        base.Dispose(disposing);
    }
}
