using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace DevTools.Tools;

/// <summary>大文本虚拟滚动查看器：只渲染可视行，支持行号与整段复制，10MB 级文本也能流畅滚动。</summary>
public sealed class JsonVirtualTextView : ScrollableControl
{
    private const int LineHeight = 18;
    private const int GutterWidth = 64;
    private const int TextPadding = 8;
    private const int GutterTextRightPadding = 8;
    private const int MaxContentWidth = 6000;
    private const int WidthSampleCount = 200;

    private static readonly Color GutterBackColor = Color.FromArgb(247, 248, 250);
    private static readonly Color GutterTextColor = Color.FromArgb(150, 156, 166);
    private static readonly Color GutterBorderColor = Color.FromArgb(228, 231, 237);
    private static readonly Color TextColor = Color.FromArgb(32, 33, 36);

    private readonly Font _lineFont = new Font("Consolas", 9.5F);
    private readonly Font _gutterFont = new Font("Consolas", 9F);
    private readonly ContextMenuStrip _menu;

    private string _text = string.Empty;
    private int[] _lineStarts = Array.Empty<int>();
    private int _lineCount;
    private int _contentWidth;

    public JsonVirtualTextView()
    {
        SetStyle(
            ControlStyles.UserPaint
            | ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw
            | ControlStyles.Selectable,
            true);

        AutoScroll = true;
        TabStop = true;
        BackColor = Color.White;

        _menu = new ContextMenuStrip();
        _menu.Items.Add("复制全部", null, (_, _) => CopyAll());
        ContextMenuStrip = _menu;
    }

    /// <summary>整段复制后触发，用于页面提示。</summary>
    public event EventHandler<JsonCopyEventArgs>? CopyFeedback;

    /// <summary>当前完整文本。</summary>
    public string TextValue => _text;

    /// <summary>行数。</summary>
    public int LineCount => _lineCount;

    /// <summary>设置展示文本（构建行索引，O(n)）。</summary>
    public void SetText(string? text)
    {
        _text = text ?? string.Empty;
        BuildLineIndex();
        AutoScrollPosition = new Point(0, 0);
        AutoScrollMinSize = new Size(
            Math.Max(ClientSize.Width, _contentWidth + GutterWidth + TextPadding * 2),
            Math.Max(ClientSize.Height, _lineCount * LineHeight + TextPadding * 2));
        Invalidate();
    }

    /// <summary>清空内容。</summary>
    public void Clear() => SetText(string.Empty);

    /// <summary>复制全部文本。</summary>
    public void CopyAll()
    {
        if (_text.Length == 0)
        {
            CopyFeedback?.Invoke(this, new JsonCopyEventArgs(false, "没有可复制的内容"));
            return;
        }

        try
        {
            Clipboard.SetText(_text);
            CopyFeedback?.Invoke(this, new JsonCopyEventArgs(true, "已复制全部内容（" + _text.Length + " 字符）"));
        }
        catch (ExternalException ex)
        {
            CopyFeedback?.Invoke(this, new JsonCopyEventArgs(false, "复制失败：" + ex.Message));
        }
        catch (ThreadStateException ex)
        {
            CopyFeedback?.Invoke(this, new JsonCopyEventArgs(false, "复制失败：" + ex.Message));
        }
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.C))
        {
            CopyAll();
            return true;
        }

        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);

        var offsetX = AutoScrollPosition.X;
        var offsetY = AutoScrollPosition.Y;

        using (var gutterBrush = new SolidBrush(GutterBackColor))
        {
            e.Graphics.FillRectangle(gutterBrush, new Rectangle(0, 0, GutterWidth, ClientSize.Height));
        }

        using (var borderPen = new Pen(GutterBorderColor))
        {
            e.Graphics.DrawLine(borderPen, GutterWidth - 1, 0, GutterWidth - 1, ClientSize.Height);
        }

        if (_lineCount == 0)
        {
            return;
        }

        var firstLine = Math.Max(0, (-offsetY - TextPadding) / LineHeight);
        var visibleCount = ClientSize.Height / LineHeight + 2;
        var lastLine = Math.Min(_lineCount - 1, firstLine + visibleCount);
        var textLeft = GutterWidth + TextPadding + offsetX;
        var textWidth = Math.Max(1, ClientSize.Width - GutterWidth - TextPadding);

        for (var line = firstLine; line <= lastLine; line++)
        {
            var y = TextPadding + line * LineHeight + offsetY;

            TextRenderer.DrawText(
                e.Graphics,
                (line + 1).ToString(),
                _gutterFont,
                new Rectangle(0, y, GutterWidth - GutterTextRightPadding, LineHeight),
                GutterTextColor,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            var content = GetLine(line);
            if (content.Length == 0)
            {
                continue;
            }

            TextRenderer.DrawText(
                e.Graphics,
                content,
                _lineFont,
                new Rectangle(textLeft, y, textWidth, LineHeight),
                TextColor,
                TextFormatFlags.Left
                | TextFormatFlags.VerticalCenter
                | TextFormatFlags.NoPadding
                | TextFormatFlags.NoPrefix
                | TextFormatFlags.SingleLine);
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
    }

    private void BuildLineIndex()
    {
        var count = 1;
        for (var i = 0; i < _text.Length; i++)
        {
            if (_text[i] == '\n')
            {
                count++;
            }
        }

        _lineStarts = new int[count + 1];
        var line = 0;
        _lineStarts[line++] = 0;
        for (var i = 0; i < _text.Length; i++)
        {
            if (_text[i] == '\n')
            {
                _lineStarts[line++] = i + 1;
            }
        }

        _lineStarts[count] = _text.Length;
        _lineCount = count;
        _contentWidth = EstimateContentWidth();
    }

    private int EstimateContentWidth()
    {
        if (_lineCount == 0)
        {
            return 0;
        }

        var step = Math.Max(1, _lineCount / WidthSampleCount);
        var maxWidth = 0;
        for (var line = 0; line < _lineCount; line += step)
        {
            var width = TextRenderer.MeasureText(
                GetLine(line),
                _lineFont,
                new Size(int.MaxValue, LineHeight),
                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;
            if (width > maxWidth)
            {
                maxWidth = width;
            }

            if (maxWidth >= MaxContentWidth)
            {
                return MaxContentWidth;
            }
        }

        return maxWidth;
    }

    private string GetLine(int line)
    {
        var start = _lineStarts[line];
        var end = _lineStarts[line + 1];
        var length = end - start;
        if (length > 0 && _text[end - 1] == '\n')
        {
            length--;
        }

        if (length > 0 && _text[start + length - 1] == '\r')
        {
            length--;
        }

        return length <= 0 ? string.Empty : _text.Substring(start, length);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _lineFont.Dispose();
            _gutterFont.Dispose();
            _menu.Dispose();
        }

        base.Dispose(disposing);
    }
}
