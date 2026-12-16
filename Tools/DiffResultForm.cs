using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using DiffPlex.DiffBuilder.Model;

namespace DevTools.Tools;

/// <summary>文本对比结果窗口：左右双栏展示差异，支持上一处/下一处差异跳转与同步滚动。</summary>
public sealed class DiffResultForm : Form
{
    private const int ToolbarHeight = 48;
    private const int PaneHeaderHeight = 30;
    private const int MinPanelWidth = 160;
    private const int EmGetScrollPos = 0x04DD;
    private const int EmSetScrollPos = 0x04DE;
    private const int MouseWheelDelta = 120;

    private static readonly Color PanelBackColor = Color.FromArgb(250, 251, 252);
    private static readonly Color DeletedLineColor = Color.FromArgb(255, 230, 230);
    private static readonly Color InsertedLineColor = Color.FromArgb(230, 244, 230);
    private static readonly Color ImaginaryLineColor = Color.FromArgb(245, 245, 245);
    private static readonly Color CurrentDeletedColor = Color.FromArgb(255, 199, 199);
    private static readonly Color CurrentInsertedColor = Color.FromArgb(183, 225, 187);
    private static readonly Color TextColor = Color.FromArgb(32, 33, 36);

    private readonly GripSplitContainer _split = new GripSplitContainer
    {
        Dock = DockStyle.Fill,
        Orientation = Orientation.Vertical,
    };

    private readonly ScrollAwareRichTextBox _leftText = new ScrollAwareRichTextBox
    {
        Dock = DockStyle.Fill,
        ReadOnly = true,
        BorderStyle = BorderStyle.None,
        WordWrap = false,
        ScrollBars = RichTextBoxScrollBars.Both,
        DetectUrls = false,
        HideSelection = false,
        BackColor = Color.White,
        Font = new Font("Consolas", 9.5F),
    };

    private readonly ScrollAwareRichTextBox _rightText = new ScrollAwareRichTextBox
    {
        Dock = DockStyle.Fill,
        ReadOnly = true,
        BorderStyle = BorderStyle.None,
        WordWrap = false,
        ScrollBars = RichTextBoxScrollBars.Both,
        DetectUrls = false,
        HideSelection = false,
        BackColor = Color.White,
        Font = new Font("Consolas", 9.5F),
    };

    private readonly OutlineButton _btnPrev = new OutlineButton
    {
        Text = "↑ 查看上一处差异",
        Width = 140,
        Height = 30,
        ForeColor = TextColor,
        Font = new Font("Microsoft YaHei UI", 9F),
    };

    private readonly OutlineButton _btnNext = new OutlineButton
    {
        Text = "↓ 查看下一处差异",
        Width = 140,
        Height = 30,
        ForeColor = TextColor,
        Font = new Font("Microsoft YaHei UI", 9F),
    };

    private readonly Label _lblStatus = new Label
    {
        Dock = DockStyle.Fill,
        TextAlign = ContentAlignment.MiddleRight,
        Padding = new Padding(0, 0, 14, 0),
        ForeColor = SystemColors.GrayText,
        Font = new Font("Microsoft YaHei UI", 9F),
    };

    private readonly ContextMenuStrip _leftMenu = new ContextMenuStrip();
    private readonly ContextMenuStrip _rightMenu = new ContextMenuStrip();

    private readonly List<int> _leftLineStarts = new List<int>();
    private readonly List<int> _rightLineStarts = new List<int>();
    private readonly List<DiffRange> _diffRanges = new List<DiffRange>();

    private DiffPaneModel? _oldPane;
    private DiffPaneModel? _newPane;
    private int _currentIndex = -1;
    private bool _syncingScroll;

    public DiffResultForm(SideBySideDiffModel model)
    {
        Text = "文本对比结果";
        Font = new Font("Microsoft YaHei UI", 9F);
        ClientSize = new Size(1200, 760);
        MinimumSize = new Size(900, 560);
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.Dpi;
        BackColor = Color.White;
        Icon = AppIcon.Load();

        _leftMenu.Items.Add("复制", null, (_, _) => _leftText.Copy());
        _leftMenu.Items.Add("全选", null, (_, _) => _leftText.SelectAll());
        _rightMenu.Items.Add("复制", null, (_, _) => _rightText.Copy());
        _rightMenu.Items.Add("全选", null, (_, _) => _rightText.SelectAll());
        _leftText.ContextMenuStrip = _leftMenu;
        _rightText.ContextMenuStrip = _rightMenu;

        _split.Panel1.Controls.Add(BuildPane("原始文本", _leftText));
        _split.Panel2.Controls.Add(BuildPane("更改后文本", _rightText));

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = Color.White,
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, ToolbarHeight));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.Controls.Add(BuildToolbar(), 0, 0);
        root.Controls.Add(_split, 0, 1);
        Controls.Add(root);

        _leftText.Scrolled += (_, _) => SyncScroll(_leftText, _rightText);
        _rightText.Scrolled += (_, _) => SyncScroll(_rightText, _leftText);
        _leftText.WheelScrolled += (_, e) => ScrollByWheel(e.Delta);
        _rightText.WheelScrolled += (_, e) => ScrollByWheel(e.Delta);
        _btnPrev.Click += (_, _) => MoveToDiff(-1);
        _btnNext.Click += (_, _) => MoveToDiff(1);

        Load += (_, _) => BeginInvoke(new Action(ApplySplitterDistance));
        ApplyModel(model);
    }

    private void ApplySplitterDistance()
    {
        if (_split.Width < MinPanelWidth * 3)
        {
            return;
        }

        _split.Panel1MinSize = MinPanelWidth;
        _split.Panel2MinSize = MinPanelWidth;
        var distance = _split.Width / 2;
        if (distance > _split.Panel1MinSize && distance < _split.Width - _split.Panel2MinSize)
        {
            _split.SplitterDistance = distance;
        }
    }

    private static Control BuildPane(string title, Control editor)
    {
        var pane = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };

        var header = new Label
        {
            Text = title,
            Dock = DockStyle.Top,
            Height = PaneHeaderHeight,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(12, 0, 0, 0),
            BackColor = PanelBackColor,
            ForeColor = SystemColors.GrayText,
        };

        var host = new Panel { Dock = DockStyle.Fill, Padding = new Padding(8), BackColor = Color.White };
        host.Controls.Add(editor);

        pane.Controls.Add(host);
        pane.Controls.Add(header);
        return pane;
    }

    private Control BuildToolbar()
    {
        var toolbar = new Panel { Dock = DockStyle.Fill, BackColor = PanelBackColor };

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Left,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = new Padding(10, 9, 0, 0),
        };

        _btnPrev.Margin = new Padding(0, 0, 8, 0);
        _btnNext.Margin = new Padding(0, 0, 8, 0);
        buttons.Controls.Add(_btnPrev);
        buttons.Controls.Add(_btnNext);

        toolbar.Controls.Add(_lblStatus);
        toolbar.Controls.Add(buttons);
        return toolbar;
    }

    private void ApplyModel(SideBySideDiffModel model)
    {
        _oldPane = model.OldText;
        _newPane = model.NewText;

        var lineCount = Math.Max(_oldPane.Lines.Count, _newPane.Lines.Count);
        _leftText.Text = BuildDisplayText(_oldPane, lineCount);
        _rightText.Text = BuildDisplayText(_newPane, lineCount);

        BuildLineStarts(_leftText.Text, _leftLineStarts);
        BuildLineStarts(_rightText.Text, _rightLineStarts);

        CollectDiffRanges(lineCount);

        ApplyBaseColors();

        _btnPrev.Enabled = _diffRanges.Count > 0;
        _btnNext.Enabled = _diffRanges.Count > 0;

        if (_diffRanges.Count == 0)
        {
            _lblStatus.Text = "两侧文本完全一致（共 " + lineCount + " 行）";
            return;
        }

        _currentIndex = -1;
        MoveToDiff(1);
    }

    private static string BuildDisplayText(DiffPaneModel pane, int lineCount)
    {
        var builder = new StringBuilder();
        for (var i = 0; i < lineCount; i++)
        {
            if (i > 0)
            {
                builder.Append('\n');
            }

            if (i < pane.Lines.Count)
            {
                builder.Append(pane.Lines[i].Text ?? string.Empty);
            }
        }

        return builder.ToString();
    }

    private static void BuildLineStarts(string text, List<int> lineStarts)
    {
        lineStarts.Clear();
        lineStarts.Add(0);
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '\n')
            {
                lineStarts.Add(i + 1);
            }
        }

        // 哨兵偏移：最后一行的结束位置，保证最后一行也能着色与定位。
        if (lineStarts[lineStarts.Count - 1] != text.Length)
        {
            lineStarts.Add(text.Length);
        }
    }

    private void CollectDiffRanges(int lineCount)
    {
        _diffRanges.Clear();

        var start = -1;
        for (var i = 0; i < lineCount; i++)
        {
            var isDiff = IsDifferentRow(i);
            if (isDiff && start < 0)
            {
                start = i;
            }
            else if (!isDiff && start >= 0)
            {
                _diffRanges.Add(new DiffRange(start, i));
                start = -1;
            }
        }

        if (start >= 0)
        {
            _diffRanges.Add(new DiffRange(start, lineCount));
        }
    }

    private bool IsDifferentRow(int row)
    {
        var oldType = RowType(_oldPane, row);
        var newType = RowType(_newPane, row);
        return oldType != ChangeType.Unchanged || newType != ChangeType.Unchanged;
    }

    private static ChangeType RowType(DiffPaneModel? pane, int row)
    {
        if (pane is null || row < 0 || row >= pane.Lines.Count)
        {
            return ChangeType.Imaginary;
        }

        return pane.Lines[row].Type;
    }

    private void ApplyBaseColors()
    {
        var lineCount = Math.Max(_oldPane?.Lines.Count ?? 0, _newPane?.Lines.Count ?? 0);
        for (var row = 0; row < lineCount; row++)
        {
            ApplyBaseRowColors(row);
        }

        _leftText.Select(0, 0);
        _rightText.Select(0, 0);
    }

    private void RestoreBaseColors(DiffRange range)
    {
        for (var row = range.Start; row < range.End; row++)
        {
            ApplyBaseRowColors(row);
        }

        _leftText.Select(0, 0);
        _rightText.Select(0, 0);
    }

    private void ApplyBaseRowColors(int row)
    {
        var oldType = RowType(_oldPane, row);
        var newType = RowType(_newPane, row);

        var leftColor = oldType == ChangeType.Imaginary
            ? ImaginaryLineColor
            : oldType != ChangeType.Unchanged ? DeletedLineColor : Color.White;
        var rightColor = newType == ChangeType.Imaginary
            ? ImaginaryLineColor
            : newType != ChangeType.Unchanged ? InsertedLineColor : Color.White;

        ColorLine(_leftText, _leftLineStarts, row, leftColor);
        ColorLine(_rightText, _rightLineStarts, row, rightColor);
    }

    private void MoveToDiff(int delta)
    {
        if (_diffRanges.Count == 0)
        {
            return;
        }

        var previousIndex = _currentIndex;
        if (_currentIndex < 0)
        {
            _currentIndex = delta >= 0 ? 0 : _diffRanges.Count - 1;
        }
        else
        {
            _currentIndex = (_currentIndex + delta + _diffRanges.Count) % _diffRanges.Count;
        }

        // 先把上一处差异恢复为普通差异高亮。
        if (previousIndex >= 0 && previousIndex != _currentIndex)
        {
            RestoreBaseColors(_diffRanges[previousIndex]);
        }

        var range = _diffRanges[_currentIndex];
        for (var row = range.Start; row < range.End; row++)
        {
            var oldType = RowType(_oldPane, row);
            var newType = RowType(_newPane, row);

            ColorLine(_leftText, _leftLineStarts, row, oldType == ChangeType.Imaginary ? ImaginaryLineColor : CurrentDeletedColor);
            ColorLine(_rightText, _rightLineStarts, row, newType == ChangeType.Imaginary ? ImaginaryLineColor : CurrentInsertedColor);
        }

        ScrollToLine(_leftText, _leftLineStarts, range.Start);
        ScrollToLine(_rightText, _rightLineStarts, range.Start);

        _lblStatus.Text = "共 " + _diffRanges.Count + " 处差异 · 第 " + (_currentIndex + 1) + " / " + _diffRanges.Count
            + " 处 · 第 " + (range.Start + 1) + " 行";
    }

    private static void ColorLine(RichTextBox box, List<int> lineStarts, int line, Color color)
    {
        if (line < 0 || line >= lineStarts.Count - 1)
        {
            return;
        }

        var start = lineStarts[line];
        var end = lineStarts[line + 1];
        if (end <= start)
        {
            return;
        }

        box.Select(start, end - start);
        box.SelectionBackColor = color;
    }

    private static void ScrollToLine(RichTextBox box, List<int> lineStarts, int line)
    {
        if (line < 0 || line >= lineStarts.Count - 1)
        {
            return;
        }

        box.SelectionStart = lineStarts[line];
        box.SelectionLength = 0;
        box.ScrollToCaret();
    }

    private void SyncScroll(RichTextBox source, RichTextBox target)
    {
        if (_syncingScroll)
        {
            return;
        }

        _syncingScroll = true;
        try
        {
            // 直接读取源控件的像素滚动位置并设置到目标控件，避免按行差估算造成的滞后。
            var sourcePos = GetScrollPos(source.Handle);
            var targetPos = GetScrollPos(target.Handle);
            if (sourcePos.Y != targetPos.Y)
            {
                // 只同步垂直位置，水平滚动各自独立（两侧行宽可能不同）。
                SetScrollPos(target.Handle, targetPos.X, sourcePos.Y);
            }
        }
        finally
        {
            _syncingScroll = false;
        }
    }

    /// <summary>鼠标滚轮滚动：两侧统一按相同像素量滚动，避免 RichEdit 平滑滚动导致不同步。</summary>
    private void ScrollByWheel(int delta)
    {
        if (delta == 0)
        {
            return;
        }

        var notches = delta / MouseWheelDelta;
        if (notches == 0)
        {
            notches = delta > 0 ? 1 : -1;
        }

        var linesPerNotch = SystemInformation.MouseWheelScrollLines;
        if (linesPerNotch == 0)
        {
            return;
        }

        var step = linesPerNotch < 0
            ? _leftText.ClientSize.Height
            : linesPerNotch * GetLineHeight();
        if (step <= 0)
        {
            return;
        }

        var leftPos = GetScrollPos(_leftText.Handle);
        var rightPos = GetScrollPos(_rightText.Handle);
        var targetY = Math.Max(0, leftPos.Y - Math.Sign(notches) * step * Math.Abs(notches));

        _syncingScroll = true;
        try
        {
            SetScrollPos(_leftText.Handle, leftPos.X, targetY);
            SetScrollPos(_rightText.Handle, rightPos.X, targetY);
        }
        finally
        {
            _syncingScroll = false;
        }
    }

    private int GetLineHeight()
    {
        var fontHeight = _leftText.Font.Height;
        if (_leftText.TextLength == 0)
        {
            return fontHeight;
        }

        var secondLineIndex = _leftText.GetFirstCharIndexFromLine(1);
        if (secondLineIndex < 0)
        {
            return fontHeight;
        }

        var height = _leftText.GetPositionFromCharIndex(secondLineIndex).Y
            - _leftText.GetPositionFromCharIndex(0).Y;
        return height > 0 ? height : fontHeight;
    }

    private static NativePoint GetScrollPos(IntPtr handle)
    {
        var point = new NativePoint();
        SendMessage(handle, EmGetScrollPos, IntPtr.Zero, ref point);
        return point;
    }

    private static void SetScrollPos(IntPtr handle, int x, int y)
    {
        var point = new NativePoint { X = x, Y = y };
        SendMessage(handle, EmSetScrollPos, IntPtr.Zero, ref point);
    }

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, ref NativePoint lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X;
        public int Y;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _leftMenu.Dispose();
            _rightMenu.Dispose();
        }

        base.Dispose(disposing);
    }

    /// <summary>差异段：连续差异行的起止行号（含起始、不含结束）。</summary>
    private readonly struct DiffRange
    {
        public DiffRange(int start, int end)
        {
            Start = start;
            End = end;
        }

        public int Start { get; }

        public int End { get; }
    }
}
