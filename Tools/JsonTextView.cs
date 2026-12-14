using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace DevTools.Tools;

/// <summary>只读 JSON 文本视图：左侧行号栏 + 可任意选中复制的文本框。</summary>
public sealed class JsonTextView : UserControl
{
    private const int GutterWidth = 52;
    private const int GutterTextPadding = 8;
    private const int WmKeyDown = 0x0100;
    private const int WmHScroll = 0x0114;
    private const int WmVScroll = 0x0115;
    private const int WmMouseWheel = 0x020A;

    private static readonly Color GutterBackColor = Color.FromArgb(247, 248, 250);
    private static readonly Color GutterTextColor = Color.FromArgb(150, 156, 166);
    private static readonly Color GutterBorderColor = Color.FromArgb(228, 231, 237);

    private readonly ScrollAwareTextBox _editor = new ScrollAwareTextBox
    {
        Dock = DockStyle.Fill,
        Multiline = true,
        ReadOnly = true,
        BorderStyle = BorderStyle.None,
        WordWrap = false,
        ScrollBars = ScrollBars.Both,
        BackColor = Color.White,
        Font = new Font("Consolas", 9.5F),
        MaxLength = 0,
    };

    private readonly Panel _gutter = new Panel
    {
        Dock = DockStyle.Left,
        Width = GutterWidth,
        BackColor = GutterBackColor,
    };

    private readonly Font _gutterFont = new Font("Consolas", 9F);
    private readonly ContextMenuStrip _menu;

    public JsonTextView()
    {
        BackColor = Color.White;
        Font = new Font("Microsoft YaHei UI", 8.25F);

        _menu = new ContextMenuStrip();
        _menu.Items.Add("复制", null, (_, _) => _editor.Copy());
        _menu.Items.Add("全选", null, (_, _) => _editor.SelectAll());
        _editor.ContextMenuStrip = _menu;

        Controls.Add(_editor);
        Controls.Add(_gutter);

        _editor.Scrolled += (_, _) => _gutter.Invalidate();
        _editor.TextChanged += (_, _) => _gutter.Invalidate();
        _gutter.Paint += OnGutterPaint;
    }

    /// <summary>设置展示文本并回到顶部。</summary>
    public void SetText(string text)
    {
        _editor.Text = text;
        _editor.SelectionStart = 0;
        _editor.SelectionLength = 0;
        _editor.ScrollToCaret();
        _gutter.Invalidate();
    }

    /// <summary>清空内容。</summary>
    public void Clear() => SetText(string.Empty);

    private void OnGutterPaint(object? sender, PaintEventArgs e)
    {
        e.Graphics.Clear(GutterBackColor);
        using (var borderPen = new Pen(GutterBorderColor))
        {
            e.Graphics.DrawLine(borderPen, _gutter.Width - 1, 0, _gutter.Width - 1, _gutter.Height);
        }

        var totalLines = _editor.Lines.Length;
        if (totalLines == 0 || _editor.TextLength == 0)
        {
            return;
        }

        var firstVisible = _editor.GetLineFromCharIndex(_editor.GetCharIndexFromPosition(new Point(1, 1)));
        var lastVisible = _editor.GetLineFromCharIndex(
            _editor.GetCharIndexFromPosition(new Point(1, Math.Max(1, _editor.ClientSize.Height - 2))));

        using var brush = new SolidBrush(GutterTextColor);
        for (var line = Math.Max(0, firstVisible); line <= lastVisible && line < totalLines; line++)
        {
            var charIndex = _editor.GetFirstCharIndexFromLine(line);
            if (charIndex < 0)
            {
                continue;
            }

            var position = _editor.GetPositionFromCharIndex(charIndex);
            var text = (line + 1).ToString(CultureInfo.InvariantCulture);
            var size = e.Graphics.MeasureString(text, _gutterFont);
            e.Graphics.DrawString(
                text,
                _gutterFont,
                brush,
                _gutter.Width - GutterTextPadding - size.Width,
                position.Y);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _gutterFont.Dispose();
            _menu.Dispose();
        }

        base.Dispose(disposing);
    }

    /// <summary>滚动时通知外部重绘行号栏的文本框。</summary>
    private sealed class ScrollAwareTextBox : TextBox
    {
        public event EventHandler? Scrolled;

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);

            if (m.Msg == WmVScroll || m.Msg == WmHScroll || m.Msg == WmMouseWheel || m.Msg == WmKeyDown)
            {
                Scrolled?.Invoke(this, EventArgs.Empty);
            }
        }
    }
}
