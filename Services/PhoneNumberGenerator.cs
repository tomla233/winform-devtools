namespace DevTools.Services;

/// <summary>11 位手机号码随机生成（合法号段 + 8 位随机数字）。</summary>
public static class PhoneNumberGenerator
{
    private const int TailLength = 8;

    /// <summary>国内运营商常用号段。</summary>
    private static readonly string[] Prefixes =
    {
        "130", "131", "132", "133", "135", "136", "137", "138", "139",
        "145", "147",
        "150", "151", "152", "153", "155", "156", "157", "158", "159",
        "170", "171", "172", "173", "175", "176", "177", "178",
        "180", "181", "182", "183", "185", "186", "187", "188", "189",
        "198", "199",
    };

    /// <summary>生成一个手机号码。</summary>
    public static string Generate() => RandomSource.Pick(Prefixes) + RandomSource.Digits(TailLength);
}
