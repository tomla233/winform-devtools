using System;
using System.Collections.Generic;
using System.Text;

namespace DevTools.Services;

/// <summary>统一的随机数来源，避免多个 Random 实例因相同种子产生重复序列。</summary>
internal static class RandomSource
{
    private static readonly Random Generator = new Random();
    private static readonly object SyncRoot = new object();

    /// <summary>返回 [0, maxValue) 之间的随机整数。</summary>
    public static int Next(int maxValue)
    {
        lock (SyncRoot)
        {
            return Generator.Next(maxValue);
        }
    }

    /// <summary>返回 [minValue, maxValue) 之间的随机整数。</summary>
    public static int Next(int minValue, int maxValue)
    {
        lock (SyncRoot)
        {
            return Generator.Next(minValue, maxValue);
        }
    }

    /// <summary>从只读集合中随机取一个元素。</summary>
    public static T Pick<T>(IReadOnlyList<T> items)
    {
        lock (SyncRoot)
        {
            return items[Generator.Next(items.Count)];
        }
    }

    /// <summary>从字符集中随机取一个字符。</summary>
    public static char PickChar(string charset) => charset[Next(charset.Length)];

    /// <summary>生成指定长度的随机数字串。</summary>
    public static string Digits(int length)
    {
        var builder = new StringBuilder(length);
        for (var i = 0; i < length; i++)
        {
            builder.Append((char)('0' + Next(10)));
        }

        return builder.ToString();
    }

    /// <summary>从字符集中随机生成指定长度的字符串。</summary>
    public static string Chars(string charset, int length)
    {
        var builder = new StringBuilder(length);
        for (var i = 0; i < length; i++)
        {
            builder.Append(PickChar(charset));
        }

        return builder.ToString();
    }
}
