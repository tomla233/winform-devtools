using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace DevTools.Services;

/// <summary>JSON 节点类型。</summary>
public enum JsonNodeType
{
    /// <summary>对象。</summary>
    Object,

    /// <summary>数组。</summary>
    Array,

    /// <summary>字符串。</summary>
    String,

    /// <summary>数字。</summary>
    Number,

    /// <summary>布尔值。</summary>
    Boolean,

    /// <summary>null。</summary>
    Null,
}

/// <summary>JSON 节点：对象/数组含子节点，标量节点保存原始值，并持有对应的 JToken 便于精确复制。</summary>
public sealed class JsonNode
{
    public JsonNode(JsonNodeType type, string? name, string? value, JToken? token)
    {
        Type = type;
        Name = name;
        Value = value;
        Token = token;
    }

    public JsonNodeType Type { get; }

    /// <summary>属性名；数组元素与根节点为 null。</summary>
    public string? Name { get; }

    /// <summary>标量值（字符串为反转义后的内容，数字保留原始文本）。</summary>
    public string? Value { get; }

    /// <summary>对应的 Newtonsoft JSON 令牌，用于复制与格式化。</summary>
    public JToken? Token { get; }

    public List<JsonNode> Children { get; } = new List<JsonNode>();

    /// <summary>是否包含子节点。</summary>
    public bool HasChildren => Children.Count > 0;
}

/// <summary>JSON 解析结果：成功返回根节点，失败返回错误位置、JSON 路径与原因。</summary>
public sealed class JsonParseResult
{
    private JsonParseResult(bool success, JsonNode? root, JToken? token, int line, int column, string path, string message)
    {
        Success = success;
        Root = root;
        Token = token;
        Line = line;
        Column = column;
        Path = path;
        Message = message;
    }

    public bool Success { get; }

    /// <summary>展示用节点树；大内容未构建时为 null。</summary>
    public JsonNode? Root { get; }

    /// <summary>解析得到的 JSON 令牌，用于格式化与复制。</summary>
    public JToken? Token { get; }

    /// <summary>错误所在行号（从 1 开始），成功时为 0。</summary>
    public int Line { get; }

    /// <summary>错误所在列号（从 1 开始），成功时为 0。</summary>
    public int Column { get; }

    /// <summary>出错位置的 JSON 路径，如 $.a.b[0]，成功时为空字符串。</summary>
    public string Path { get; }

    /// <summary>错误原因，成功时为空字符串。</summary>
    public string Message { get; }

    public static JsonParseResult Ok(JsonNode? root, JToken? token) =>
        new JsonParseResult(true, root, token, 0, 0, string.Empty, string.Empty);

    public static JsonParseResult Fail(int line, int column, string path, string message) =>
        new JsonParseResult(false, null, null, line, column, path, message);
}

/// <summary>基于 Newtonsoft.Json 的 JSON 解析器，错误信息带行号、列号与 JSON 路径。</summary>
public static class JsonParser
{
    private const string PositionSeparator = ", line ";
    private const string PathSeparator = " Path '";

    /// <summary>解析 JSON 文本并构建展示用节点树。</summary>
    public static JsonParseResult Parse(string? text) => Parse(text, true);

    /// <summary>解析 JSON 文本；大内容可传 buildNodeTree=false 只保留 JToken，避免构建百万节点。</summary>
    public static JsonParseResult Parse(string? text, bool buildNodeTree)
    {
        if (text is null || string.IsNullOrWhiteSpace(text))
        {
            return JsonParseResult.Fail(1, 1, string.Empty, "JSON 内容为空。");
        }

        try
        {
            var token = JToken.Parse(text);
            return JsonParseResult.Ok(buildNodeTree ? Convert(token, null) : null, token);
        }
        catch (JsonReaderException ex)
        {
            // Newtonsoft 的行号从 1 开始、列号从 0 开始。
            var line = ex.LineNumber <= 0 ? 1 : (int)ex.LineNumber;
            var column = (int)ex.LinePosition + 1;
            var path = ex.Path ?? string.Empty;
            return JsonParseResult.Fail(line, column, path, CleanMessage(ex.Message));
        }
    }

    /// <summary>把 JToken 转为展示用节点树。</summary>
    private static JsonNode Convert(JToken token, string? name)
    {
        switch (token.Type)
        {
            case JTokenType.Object:
                var objectNode = new JsonNode(JsonNodeType.Object, name, null, token);
                foreach (var property in (JObject)token)
                {
                    objectNode.Children.Add(Convert(property.Value!, property.Key));
                }

                return objectNode;

            case JTokenType.Array:
                var arrayNode = new JsonNode(JsonNodeType.Array, name, null, token);
                foreach (var item in (JArray)token)
                {
                    arrayNode.Children.Add(Convert(item, null));
                }

                return arrayNode;

            case JTokenType.Integer:
            case JTokenType.Float:
                return new JsonNode(JsonNodeType.Number, name, token.ToString(Formatting.None), token);

            case JTokenType.String:
                return new JsonNode(JsonNodeType.String, name, token.Value<string>(), token);

            case JTokenType.Boolean:
                return new JsonNode(JsonNodeType.Boolean, name, token.Value<bool>() ? "true" : "false", token);

            case JTokenType.Null:
            case JTokenType.Undefined:
                return new JsonNode(JsonNodeType.Null, name, "null", token);

            default:
                return new JsonNode(JsonNodeType.String, name, token.ToString(), token);
        }
    }

    /// <summary>去掉 Newtonsoft 自动附加的「, line x, position y」与「 Path '...'」尾巴，位置由界面统一展示。</summary>
    private static string CleanMessage(string message)
    {
        var cleaned = message;
        var pathIndex = cleaned.LastIndexOf(PathSeparator, StringComparison.OrdinalIgnoreCase);
        if (pathIndex > 0)
        {
            cleaned = cleaned.Substring(0, pathIndex);
        }

        var positionIndex = cleaned.LastIndexOf(PositionSeparator, StringComparison.OrdinalIgnoreCase);
        if (positionIndex > 0)
        {
            cleaned = cleaned.Substring(0, positionIndex);
        }

        return cleaned;
    }
}
