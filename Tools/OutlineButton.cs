using System.Drawing;
using System.Windows.Forms;

namespace DevTools.Tools;

/// <summary>带彩色描边的按钮：白底 + 指定颜色边框，悬停与按下有背景反馈，便于一眼识别为按钮。</summary>
public sealed class OutlineButton : Button
{
    private bool _hovered;
    private bool _pressed;

    public OutlineButton()
    {
        SetStyle(
            ControlStyles.UserPaint
            | ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw,
            true);

        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        BackColor = Color.White;
        ForeColor = UiTheme.TextColor;
        UseVisualStyleBackColor = false;
        Cursor = Cursors.Hand;
    }

    /// <summary>描边宽度，默认 1 像素；主操作可设为 2。</summary>
    public int BorderWidth { get; set; } = 1;

    /// <summary>描边颜色，默认强调蓝。</summary>
    public Color BorderColor { get; set; } = UiTheme.AccentColor;

    /// <summary>鼠标悬停时的背景色。</summary>
    public Color HoverBackColor { get; set; } = UiTheme.AccentHoverColor;

    /// <summary>鼠标按下时的背景色。</summary>
    public Color PressedBackColor { get; set; } = UiTheme.AccentPressedColor;

    protected override void OnPaint(PaintEventArgs pevent)
    {
        var background = _pressed ? PressedBackColor : _hovered ? HoverBackColor : BackColor;
        using (var brush = new SolidBrush(background))
        {
            pevent.Graphics.FillRectangle(brush, ClientRectangle);
        }

        var borderWidth = BorderWidth < 1 ? 1 : BorderWidth;
        var borderColor = Enabled ? BorderColor : UiTheme.BorderColor;
        var borderRect = new Rectangle(
            ClientRectangle.Left,
            ClientRectangle.Top,
            ClientRectangle.Width - borderWidth,
            ClientRectangle.Height - borderWidth);
        using (var pen = new Pen(borderColor, borderWidth))
        {
            pevent.Graphics.DrawRectangle(pen, borderRect);
        }

        var textColor = Enabled ? ForeColor : SystemColors.GrayText;
        var textBounds = new Rectangle(ClientRectangle.Left + borderWidth, ClientRectangle.Top, ClientRectangle.Width - borderWidth * 2, ClientRectangle.Height);
        TextRenderer.DrawText(
            pevent.Graphics,
            Text,
            Font,
            textBounds,
            textColor,
            TextFormatFlags.HorizontalCenter
            | TextFormatFlags.VerticalCenter
            | TextFormatFlags.EndEllipsis
            | TextFormatFlags.NoPrefix);
    }

    protected override void OnMouseEnter(System.EventArgs e)
    {
        base.OnMouseEnter(e);
        _hovered = true;
        Invalidate();
    }

    protected override void OnMouseLeave(System.EventArgs e)
    {
        base.OnMouseLeave(e);
        _hovered = false;
        _pressed = false;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs mevent)
    {
        base.OnMouseDown(mevent);
        _pressed = true;
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs mevent)
    {
        base.OnMouseUp(mevent);
        _pressed = false;
        Invalidate();
    }

    protected override void OnEnabledChanged(System.EventArgs e)
    {
        base.OnEnabledChanged(e);
        Invalidate();
    }
}
