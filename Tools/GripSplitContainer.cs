using System.Drawing;
using System.Windows.Forms;

namespace DevTools.Tools;

/// <summary>带可见拖动指示的分割容器：加宽分割条并绘制三点拖动符号。</summary>
public sealed class GripSplitContainer : SplitContainer
{
    private const int GripDotCount = 3;
    private const int GripDotSize = 3;
    private const int GripDotGap = 4;

    private static readonly Color SplitterColor = Color.FromArgb(214, 219, 227);
    private static readonly Color GripColor = Color.FromArgb(140, 148, 160);

    public GripSplitContainer()
    {
        SplitterWidth = 9;
        BackColor = SplitterColor;
        SetStyle(ControlStyles.ResizeRedraw, true);
        SplitterMoved += (_, _) => Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);

        var splitterRect = Orientation == Orientation.Vertical
            ? new Rectangle(SplitterDistance, 0, SplitterWidth, Height)
            : new Rectangle(0, SplitterDistance, Width, SplitterWidth);

        using (var background = new SolidBrush(SplitterColor))
        {
            e.Graphics.FillRectangle(background, splitterRect);
        }

        using var grip = new SolidBrush(GripColor);
        var centerX = splitterRect.Left + splitterRect.Width / 2;
        var centerY = splitterRect.Top + splitterRect.Height / 2;

        if (Orientation == Orientation.Vertical)
        {
            var totalHeight = GripDotCount * GripDotSize + (GripDotCount - 1) * GripDotGap;
            var startY = centerY - totalHeight / 2;
            for (var i = 0; i < GripDotCount; i++)
            {
                var y = startY + i * (GripDotSize + GripDotGap);
                e.Graphics.FillRectangle(grip, centerX - GripDotSize / 2, y, GripDotSize, GripDotSize);
            }
        }
        else
        {
            var totalWidth = GripDotCount * GripDotSize + (GripDotCount - 1) * GripDotGap;
            var startX = centerX - totalWidth / 2;
            for (var i = 0; i < GripDotCount; i++)
            {
                var x = startX + i * (GripDotSize + GripDotGap);
                e.Graphics.FillRectangle(grip, x, centerY - GripDotSize / 2, GripDotSize, GripDotSize);
            }
        }
    }
}
