using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace DevTools.Tools;

/// <summary>号码行点击事件参数。</summary>
public sealed class NumberRowEventArgs : EventArgs
{
    public NumberRowEventArgs(int index, string value)
    {
        Index = index;
        Value = value;
    }

    public int Index { get; }

    public string Value { get; }
}

/// <summary>
/// 号码列表：自绘多行号码（默认 10 行），点击某行触发复制；
/// 已复制的行文字变红并高亮，避免为每行创建一个控件拖慢首次布局。
/// </summary>
public sealed class NumberListView : Control
{
    private const int PreferredRowHeight = 28;
    private const int MinRowHeight = 20;
    private const int TextLeftPadding = 8;

    private static readonly Color RowBackColor = Color.White;
    private static readonly Color CopiedBackColor = Color.FromArgb(232, 240, 254);
    private static readonly Color TextColor = Color.FromArgb(32, 33, 36);
    private static readonly Color CopiedTextColor = Color.Red;
    private static readonly Color HoverBackColor = Color.FromArgb(245, 248, 255);

    private readonly List<string> _values = new List<string>(10);
    private readonly HashSet<int> _copiedRows = new HashSet<int>();
    private readonly Font _rowFont = new Font("Consolas", 9F);

    private int _hoverIndex = -1;

    public NumberListView()
    {
        SetStyle(
            ControlStyles.UserPaint
            | ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw,
            true);

        BackColor = Color.White;
        Cursor = Cursors.Hand;
        DoubleBuffered = true;
    }

    /// <summary>点击某行号码时触发，由调用方执行复制。</summary>
    public event EventHandler<NumberRowEventArgs>? RowClicked;

    /// <summary>设置号码文本并清除已复制标记。</summary>
    public void SetValues(IReadOnlyList<string> values)
    {
        _values.Clear();
        for (var i = 0; i < values.Count; i++)
        {
            _values.Add(values[i]);
        }

        _copiedRows.Clear();
        _hoverIndex = -1;
        Invalidate();
    }

    /// <summary>标记某行已复制（文字变红、背景高亮）。</summary>
    public void MarkCopied(int index)
    {
        if (index < 0 || index >= _values.Count)
        {
            return;
        }

        _copiedRows.Add(index);
        InvalidateRow(index);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);

        var rowHeight = GetRowHeight();
        for (var i = 0; i < _values.Count; i++)
        {
            var rowRect = new Rectangle(0, i * rowHeight, Width, rowHeight);
            if (rowRect.Top >= Height)
            {
                break;
            }

            var background = _copiedRows.Contains(i)
                ? CopiedBackColor
                : i == _hoverIndex ? HoverBackColor : RowBackColor;
            using (var brush = new SolidBrush(background))
            {
                e.Graphics.FillRectangle(brush, rowRect);
            }

            var textColor = _copiedRows.Contains(i) ? CopiedTextColor : TextColor;
            TextRenderer.DrawText(
                e.Graphics,
                _values[i],
                _rowFont,
                new Rectangle(rowRect.Left + TextLeftPadding, rowRect.Top, rowRect.Width - TextLeftPadding * 2, rowRect.Height),
                textColor,
                TextFormatFlags.Left
                | TextFormatFlags.VerticalCenter
                | TextFormatFlags.EndEllipsis
                | TextFormatFlags.NoPrefix
                | TextFormatFlags.NoPadding);
        }
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button != MouseButtons.Left)
        {
            return;
        }

        var index = GetRowIndex(e.Y);
        if (index < 0 || index >= _values.Count || _values[index].Length == 0)
        {
            return;
        }

        RowClicked?.Invoke(this, new NumberRowEventArgs(index, _values[index]));
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var index = GetRowIndex(e.Y);
        if (index == _hoverIndex)
        {
            return;
        }

        var previous = _hoverIndex;
        _hoverIndex = index;
        InvalidateRow(previous);
        InvalidateRow(index);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        var previous = _hoverIndex;
        _hoverIndex = -1;
        InvalidateRow(previous);
    }

    private int GetRowHeight() =>
        Math.Max(MinRowHeight, Math.Min(PreferredRowHeight, Height / Math.Max(1, _values.Count)));

    private int GetRowIndex(int y)
    {
        var rowHeight = GetRowHeight();
        if (rowHeight <= 0)
        {
            return -1;
        }

        var index = y / rowHeight;
        return index >= 0 && index < _values.Count ? index : -1;
    }

    private void InvalidateRow(int index)
    {
        if (index < 0 || index >= _values.Count)
        {
            return;
        }

        var rowHeight = GetRowHeight();
        Invalidate(new Rectangle(0, index * rowHeight, Width, rowHeight));
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _rowFont.Dispose();
        }

        base.Dispose(disposing);
    }
}
