using System;
using System.Drawing;
using System.Windows.Forms;

namespace DevTools.Tools;

/// <summary>窗体级提示展示器：把 ToastOverlay 挂在窗体上并置顶，避免被页面控件遮挡。</summary>
internal static class ToastPresenter
{
    private const int TopMargin = 16;

    /// <summary>在来源控件所在窗体的顶部居中显示提示。</summary>
    public static void Show(Control? source, string message, bool success)
    {
        var form = source?.FindForm();
        if (form is null || form.IsDisposed)
        {
            return;
        }

        var overlay = EnsureOverlay(form);
        overlay.ShowMessage(message, success, form.ClientSize.Width);
        CenterOverlay(overlay, form);
    }

    private static ToastOverlay EnsureOverlay(Form form)
    {
        foreach (Control control in form.Controls)
        {
            if (control is ToastOverlay existing)
            {
                return existing;
            }
        }

        var overlay = new ToastOverlay();
        form.Controls.Add(overlay);
        overlay.BringToFront();
        form.Resize += (_, _) =>
        {
            if (overlay.Visible)
            {
                CenterOverlay(overlay, form);
            }
        };

        return overlay;
    }

    private static void CenterOverlay(ToastOverlay overlay, Form form)
    {
        var x = (form.ClientSize.Width - overlay.Width) / 2;
        overlay.Location = new Point(Math.Max(0, x), TopMargin);
        overlay.BringToFront();
    }
}
