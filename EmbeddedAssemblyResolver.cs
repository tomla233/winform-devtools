using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

namespace DevTools;

/// <summary>从嵌入资源加载第三方程序集，保证发布产物为单个 exe。</summary>
internal static class EmbeddedAssemblyResolver
{
    private static readonly Dictionary<string, string> ResourceMap =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Newtonsoft.Json"] = "devTools.Newtonsoft.Json.dll",
            ["DiffPlex"] = "devTools.DiffPlex.dll",
        };

    private static bool _registered;

    /// <summary>注册程序集解析回调，必须在任何第三方类型被加载前调用。</summary>
    public static void Register()
    {
        if (_registered)
        {
            return;
        }

        AppDomain.CurrentDomain.AssemblyResolve += OnAssemblyResolve;
        _registered = true;
    }

    private static Assembly? OnAssemblyResolve(object? sender, ResolveEventArgs args)
    {
        var assemblyName = new AssemblyName(args.Name).Name;
        if (assemblyName is null || !ResourceMap.TryGetValue(assemblyName, out var resourceName))
        {
            return null;
        }

        var hostAssembly = typeof(EmbeddedAssemblyResolver).Assembly;
        using var stream = hostAssembly.GetManifestResourceStream(resourceName);
        if (stream is null)
        {
            return null;
        }

        using var buffer = new MemoryStream((int)stream.Length);
        stream.CopyTo(buffer);
        return Assembly.Load(buffer.ToArray());
    }
}
