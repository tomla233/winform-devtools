using System;
using System.Text;
using DevTools.Data;

namespace DevTools.Services;

/// <summary>身份证号码生成选项：出生日期区间、省级行政区与性别。</summary>
public sealed class IdCardOptions
{
    public IdCardOptions(DateTime birthDateFrom, DateTime birthDateTo, string? provinceCode, bool isMale)
    {
        BirthDateFrom = birthDateFrom;
        BirthDateTo = birthDateTo;
        ProvinceCode = provinceCode;
        IsMale = isMale;
    }

    /// <summary>出生日期下限（含）。</summary>
    public DateTime BirthDateFrom { get; }

    /// <summary>出生日期上限（含）。</summary>
    public DateTime BirthDateTo { get; }

    /// <summary>省级行政区代码前两位；为 null 时随机。</summary>
    public string? ProvinceCode { get; }

    /// <summary>是否男性（顺序码为奇数）。</summary>
    public bool IsMale { get; }
}

/// <summary>18 位居民身份证号码随机生成（GB 11643 校验位）。</summary>
public static class IdCardGenerator
{
    private const int MinCityCode = 1;
    private const int MaxCityCode = 20;
    private const int MinDistrictCode = 1;
    private const int MaxDistrictCode = 30;
    private const int SequenceRange = 500;
    private const int CheckCodeDivisor = 11;

    /// <summary>加权因子，对应前 17 位。</summary>
    private static readonly int[] Weights = { 7, 9, 10, 5, 8, 4, 2, 1, 6, 3, 7, 9, 10, 5, 8, 4, 2 };

    /// <summary>校验码映射表，下标为加权和模 11 的结果。</summary>
    private const string CheckCodeMap = "10X98765432";

    /// <summary>生成一个身份证号码。</summary>
    public static string Generate(IdCardOptions options)
    {
        var birthDate = PickBirthDate(options);

        var provinceCode = options.ProvinceCode ?? RandomSource.Pick(ProvinceCatalog.All).Code;
        var body = new StringBuilder(17);
        body.Append(provinceCode)
            .Append(RandomSource.Next(MinCityCode, MaxCityCode + 1).ToString("00"))
            .Append(RandomSource.Next(MinDistrictCode, MaxDistrictCode + 1).ToString("00"))
            .Append(birthDate.ToString("yyyyMMdd"))
            .Append(NextSequenceCode(options.IsMale));

        return body.Append(CalculateCheckCode(body.ToString())).ToString();
    }

    /// <summary>把年龄区间换算为出生日期区间。</summary>
    public static (DateTime From, DateTime To) AgeRangeToBirthDates(int minAge, int maxAge, DateTime today)
    {
        var lowerAge = Math.Min(minAge, maxAge);
        var upperAge = Math.Max(minAge, maxAge);
        var from = today.Date.AddYears(-upperAge);
        var to = today.Date.AddYears(-lowerAge);
        return (from, to);
    }

    private static DateTime PickBirthDate(IdCardOptions options)
    {
        var from = options.BirthDateFrom.Date;
        var to = options.BirthDateTo.Date;
        if (from > to)
        {
            var swap = from;
            from = to;
            to = swap;
        }

        var today = DateTime.Today;
        if (to > today)
        {
            to = today;
        }

        if (from > to)
        {
            from = to;
        }

        var days = (to - from).Days;
        return from.AddDays(RandomSource.Next(days + 1));
    }

    private static string NextSequenceCode(bool isMale)
    {
        var sequence = RandomSource.Next(SequenceRange) * 2 + (isMale ? 1 : 0);
        return sequence.ToString("000");
    }

    private static char CalculateCheckCode(string body)
    {
        var sum = 0;
        for (var i = 0; i < Weights.Length; i++)
        {
            sum += (body[i] - '0') * Weights[i];
        }

        return CheckCodeMap[sum % CheckCodeDivisor];
    }
}
