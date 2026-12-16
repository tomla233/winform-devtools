using System;
using System.Windows.Forms;

namespace DevTools.Tools;

/// <summary>滚动时触发事件的富文本框，用于双栏对比文本的同步滚动。</summary>
public sealed class ScrollAwareRichTextBox : RichTextBox
{
    private const int WmKeyDown = 0x0100;
    private const int WmHScroll = 0x0114;
    private const int WmVScroll = 0x0115;
    private const int WmMouseWheel = 0x020A;
    private const int WheelDeltaShift = 16;

    /// <summary>发生垂直/水平滚动或按键滚动时触发。</summary>
    public event EventHandler? Scrolled;

    /// <summary>
    /// 鼠标滚轮滚动时触发。会拦截 RichEdit 默认的平滑滚动，由宿主统一滚动双栏，
    /// 避免平滑动画期间读取到旧滚动位置导致另一侧滞后。
    /// </summary>
    public event EventHandler<MouseWheelDeltaEventArgs>? WheelScrolled;

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WmMouseWheel && WheelScrolled is not null)
        {
            var delta = (short)((m.WParam.ToInt64() >> WheelDeltaShift) & 0xFFFF);
            WheelScrolled.Invoke(this, new MouseWheelDeltaEventArgs(delta));
            return;
        }

        base.WndProc(ref m);

        if (m.Msg == WmVScroll || m.Msg == WmHScroll || m.Msg == WmKeyDown)
        {
            Scrolled?.Invoke(this, EventArgs.Empty);
        }
    }
}

/// <summary>鼠标滚轮滚动事件参数。</summary>
public sealed class MouseWheelDeltaEventArgs : EventArgs
{
    public MouseWheelDeltaEventArgs(int delta)
    {
        Delta = delta;
    }

    /// <summary>滚轮增量：正数向上滚动，120 为一个刻度。</summary>
    public int Delta { get; }
}
