using System.Text;
using DevTools.Data;

namespace DevTools.Services;

/// <summary>18 位统一社会信用代码随机生成（GB 32100-2015 字符集与校验位）。</summary>
public static class CreditCodeGenerator
{
    private const int SubjectCodeLength = 9;
    private const int MinCityCode = 1;
    private const int MaxCityCode = 20;
    private const int MinDistrictCode = 1;
    private const int MaxDistrictCode = 30;

    /// <summary>允许使用的字符集，不含 I、O、S、V、Z。</summary>
    private const string Charset = "0123456789ABCDEFGHJKLMNPQRTUWXY";

    /// <summary>校验码加权因子，对应前 17 位。</summary>
    private static readonly int[] Weights = { 1, 3, 9, 27, 19, 26, 16, 17, 20, 29, 25, 13, 8, 24, 10, 30, 28 };

    /// <summary>登记管理部门 + 机构类别，91/92/93 为工商企业，94 为农业合作社。</summary>
    private static readonly string[] AuthorityCodes = { "91", "92", "93", "94" };

    /// <summary>生成一个统一社会信用代码。</summary>
    public static string Generate()
    {
        var body = new StringBuilder(17);
        body.Append(RandomSource.Pick(AuthorityCodes))
            .Append(RandomSource.Pick(ProvinceCatalog.All).Code)
            .Append(RandomSource.Next(MinCityCode, MaxCityCode + 1).ToString("00"))
            .Append(RandomSource.Next(MinDistrictCode, MaxDistrictCode + 1).ToString("00"))
            .Append(RandomSource.Chars(Charset, SubjectCodeLength));

        return body.Append(CalculateCheckCode(body.ToString())).ToString();
    }

    private static char CalculateCheckCode(string body)
    {
        var sum = 0;
        for (var i = 0; i < Weights.Length; i++)
        {
            sum += Charset.IndexOf(body[i]) * Weights[i];
        }

        var remainder = 31 - (sum % 31);
        return Charset[remainder == 31 ? 0 : remainder];
    }
}
