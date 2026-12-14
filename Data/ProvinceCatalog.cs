using System.Collections.Generic;

namespace DevTools.Data;

/// <summary>省级行政区（行政区划代码前两位 + 名称）。</summary>
public sealed class ProvinceOption
{
    public ProvinceOption(string code, string name)
    {
        Code = code;
        Name = name;
    }

    /// <summary>行政区划代码前两位，用于身份证与统一社会信用代码地址码。</summary>
    public string Code { get; }

    public string Name { get; }

    public override string ToString() => Name;
}

/// <summary>省级行政区码值（GB/T 2260），仅收录省级。</summary>
public static class ProvinceCatalog
{
    public static IReadOnlyList<ProvinceOption> All { get; } = new List<ProvinceOption>(34)
    {
        new ProvinceOption("11", "北京市"),
        new ProvinceOption("12", "天津市"),
        new ProvinceOption("13", "河北省"),
        new ProvinceOption("14", "山西省"),
        new ProvinceOption("15", "内蒙古自治区"),
        new ProvinceOption("21", "辽宁省"),
        new ProvinceOption("22", "吉林省"),
        new ProvinceOption("23", "黑龙江省"),
        new ProvinceOption("31", "上海市"),
        new ProvinceOption("32", "江苏省"),
        new ProvinceOption("33", "浙江省"),
        new ProvinceOption("34", "安徽省"),
        new ProvinceOption("35", "福建省"),
        new ProvinceOption("36", "江西省"),
        new ProvinceOption("37", "山东省"),
        new ProvinceOption("41", "河南省"),
        new ProvinceOption("42", "湖北省"),
        new ProvinceOption("43", "湖南省"),
        new ProvinceOption("44", "广东省"),
        new ProvinceOption("45", "广西壮族自治区"),
        new ProvinceOption("46", "海南省"),
        new ProvinceOption("50", "重庆市"),
        new ProvinceOption("51", "四川省"),
        new ProvinceOption("52", "贵州省"),
        new ProvinceOption("53", "云南省"),
        new ProvinceOption("54", "西藏自治区"),
        new ProvinceOption("61", "陕西省"),
        new ProvinceOption("62", "甘肃省"),
        new ProvinceOption("63", "青海省"),
        new ProvinceOption("64", "宁夏回族自治区"),
        new ProvinceOption("65", "新疆维吾尔自治区"),
        new ProvinceOption("71", "台湾省"),
        new ProvinceOption("81", "香港特别行政区"),
        new ProvinceOption("82", "澳门特别行政区"),
    }.AsReadOnly();
}
