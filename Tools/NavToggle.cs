using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace DevTools.Tools;

/// <summary>导航折叠/展开按钮：自绘粗箭头 + 文案，悬停高亮；折叠后箭头居中放大，更醒目。</summary>
public sealed class NavToggle : Control
{
    private const int ControlHeight = 44;
    private const int ExpandedChevronHalf = 5;
    private const int CollapsedChevronHalf = 7;
    private const float ChevronPenWidth = 2.4F;
    private const int ChevronLeft = 16;
    private const int CaptionLeft = 36;
    private const int SeparatorHeight = 1;

    private static readonly Color NavBackColor = Color.FromArgb(248, 249, 251);
    private static readonly Color HoverBackColor = Color.FromArgb(236, 240, 246);
    private static readonly Color TextColor = Color.FromArgb(64, 70, 78);
    private static readonly Color HoverChevronColor = Color.FromArgb(22, 119, 255);
    private static readonly Color SeparatorColor = Color.FromArgb(228, 231, 237);

    private bool _hovered;
    private bool _collapsed;

    public NavToggle()
    {
        SetStyle(
            ControlStyles.UserPaint
            | ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw,
            true);

        Dock = DockStyle.Top;
        Height = ControlHeight;
        BackColor = NavBackColor;
        ForeColor = TextColor;
        Font = new Font("Microsoft YaHei UI", 9.5F);
        Cursor = Cursors.Hand;
        TabStop = false;
    }

    /// <summary>是否处于折叠状态（折叠时箭头指向右侧，提示可展开）。</summary>
    public bool Collapsed
    {
        get => _collapsed;
        set
        {
            if (_collapsed == value)
            {
                return;
            }

            _collapsed = value;
            Invalidate();
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);

        using (var background = new SolidBrush(_hovered ? HoverBackColor : BackColor))
        {
            e.Graphics.FillRectangle(background, ClientRectangle);
        }

        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

        var half = _collapsed ? CollapsedChevronHalf : ExpandedChevronHalf;
        var centerX = _collapsed ? Width / 2 : ChevronLeft + half;
        var centerY = Height / 2;
        var chevronColor = _hovered ? HoverChevronColor : TextColor;

        using (var pen = new Pen(chevronColor, ChevronPenWidth)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
        })
        {
            if (_collapsed)
            {
                // » 指向右侧：点击展开
                e.Graphics.DrawLine(pen, centerX - half + 2, centerY - half, centerX + half - 2, centerY);
                e.Graphics.DrawLine(pen, centerX + half - 2, centerY, centerX - half + 2, centerY + half);
            }
            else
            {
                // « 指向左侧：点击收起
                e.Graphics.DrawLine(pen, centerX + half - 2, centerY - half, centerX - half + 2, centerY);
                e.Graphics.DrawLine(pen, centerX - half + 2, centerY, centerX + half - 2, centerY + half);
            }
        }

        if (!_collapsed)
        {
            TextRenderer.DrawText(
                e.Graphics,
                "收起",
                Font,
                new Rectangle(CaptionLeft, 0, Width - CaptionLeft, Height),
                chevronColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }

        using var separatorPen = new Pen(SeparatorColor, SeparatorHeight);
        e.Graphics.DrawLine(separatorPen, 0, Height - SeparatorHeight, Width, Height - SeparatorHeight);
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
        Invalidate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Font.Dispose();
        }

        base.Dispose(disposing);
    }
}
