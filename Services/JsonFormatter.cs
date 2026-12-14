using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace DevTools.Services;

/// <summary>JSON 文本输出：基于 Newtonsoft.Json 的缩进格式化与单行压缩。</summary>
public static class JsonFormatter
{
    /// <summary>格式化为带缩进的多行文本（2 空格缩进，不转义中文）。</summary>
    public static string Format(JsonNode? node) => Format(node?.Token);

    /// <summary>格式化 JToken。</summary>
    public static string Format(JToken? token) =>
        token is null ? string.Empty : token.ToString(Formatting.Indented);

    /// <summary>压缩为单行文本。</summary>
    public static string Minify(JsonNode? node) => Minify(node?.Token);

    /// <summary>压缩 JToken。</summary>
    public static string Minify(JToken? token) =>
        token is null ? string.Empty : token.ToString(Formatting.None);
}
