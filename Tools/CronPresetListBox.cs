using System;
using System.Drawing;
using System.Windows.Forms;
using DevTools.Services;

namespace DevTools.Tools;

/// <summary>常用 Cron 表达式双列列表：左侧名称、右侧等宽表达式，带悬停与选中高亮。</summary>
public sealed class CronPresetListBox : ListBox
{
    /// <summary>名称列占行宽比例。</summary>
    private const float NameColumnRatio = 0.55f;

    private const int HorizontalPadding = 10;
    private const int SeparatorHeight = 1;

    private static readonly Color HoverBackColor = Color.FromArgb(242, 247, 255);
    private static readonly Color SelectedBackColor = Color.FromArgb(232, 240, 254);
    private static readonly Color ExpressionColor = Color.FromArgb(4, 81, 165);

    private readonly Font _expressionFont = new Font("Consolas", 9F);

    private int _hoverIndex = -1;

    public CronPresetListBox()
    {
        DrawMode = DrawMode.OwnerDrawFixed;
        ItemHeight = 30;
        BorderStyle = BorderStyle.None;
        IntegralHeight = false;
        BackColor = Color.White;
        Font = new Font("Microsoft YaHei UI", 9F);

        // 减少自绘时的闪烁，避免悬浮高亮切换导致列表抖动。
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
        DoubleBuffered = true;
    }

    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        base.OnDrawItem(e);
        if (e.Index < 0 || e.Index >= Items.Count)
        {
            return;
        }

        var preset = Items[e.Index] as CronPreset;
        var bounds = e.Bounds;

        Color background;
        if ((e.State & DrawItemState.Selected) == DrawItemState.Selected)
        {
            background = SelectedBackColor;
        }
        else if (e.Index == _hoverIndex)
        {
            background = HoverBackColor;
        }
        else
        {
            background = Color.White;
        }

        using (var backgroundBrush = new SolidBrush(background))
        {
            e.Graphics.FillRectangle(backgroundBrush, bounds);
        }

        using (var separatorPen = new Pen(UiTheme.BorderColor, SeparatorHeight))
        {
            e.Graphics.DrawLine(
                separatorPen,
                bounds.Left,
                bounds.Bottom - SeparatorHeight,
                bounds.Right,
                bounds.Bottom - SeparatorHeight);
        }

        var nameWidth = (int)(bounds.Width * NameColumnRatio);
        var nameRect = new Rectangle(
            bounds.Left + HorizontalPadding,
            bounds.Top,
            nameWidth - HorizontalPadding,
            bounds.Height);
        var expressionRect = new Rectangle(
            bounds.Left + nameWidth,
            bounds.Top,
            bounds.Width - nameWidth - HorizontalPadding,
            bounds.Height);

        var name = preset?.Name ?? Items[e.Index].ToString();
        var expression = preset?.Expression ?? string.Empty;

        TextRenderer.DrawText(
            e.Graphics,
            name,
            Font,
            nameRect,
            UiTheme.TextColor,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

        TextRenderer.DrawText(
            e.Graphics,
            expression,
            _expressionFont,
            expressionRect,
            ExpressionColor,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var index = IndexFromPoint(e.Location);
        if (index == _hoverIndex)
        {
            return;
        }

        var previous = _hoverIndex;
        _hoverIndex = index;

        // 只重绘受影响的行，避免整列表重绘造成抖动。
        InvalidateItem(previous);
        InvalidateItem(index);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        var previous = _hoverIndex;
        _hoverIndex = -1;
        InvalidateItem(previous);
    }

    private void InvalidateItem(int index)
    {
        if (index < 0 || index >= Items.Count)
        {
            return;
        }

        var rect = GetItemRectangle(index);
        if (rect.Height > 0 && rect.Bottom > 0)
        {
            Invalidate(rect);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _expressionFont.Dispose();
        }

        base.Dispose(disposing);
    }
}
