using System;
using System.Drawing;
using System.IO;

namespace DevTools;

/// <summary>提供应用图标（来自嵌入资源 app.ico）。</summary>
internal static class AppIcon
{
    private const string ResourceName = "DevTools.app.ico";

    public static Icon? Load()
    {
        var stream = typeof(AppIcon).Assembly.GetManifestResourceStream(ResourceName);
        if (stream is null)
        {
            return null;
        }

        using (stream)
        {
            return new Icon(stream);
        }
    }
}
