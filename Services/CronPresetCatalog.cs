using System.Collections.Generic;

namespace DevTools.Services;

/// <summary>常用 Cron 表达式（名称 + 表达式）。</summary>
public sealed class CronPreset
{
    public CronPreset(string name, string expression)
    {
        Name = name;
        Expression = expression;
    }

    public string Name { get; }

    public string Expression { get; }

    public override string ToString() => Name + "    " + Expression;
}

/// <summary>常用 Cron 表达式目录，按方言分组，双击可填入输入框。</summary>
public static class CronPresetCatalog
{
    private static readonly IReadOnlyList<CronPreset> QuartzPresets = new List<CronPreset>(16)
    {
        new CronPreset("每天早晨 9 点执行", "0 0 9 * * ?"),
        new CronPreset("每天晚上 19 点执行", "0 0 19 * * ?"),
        new CronPreset("每天凌晨 0 点执行", "0 0 0 * * ?"),
        new CronPreset("每天凌晨 0 点 10 分执行", "0 10 0 * * ?"),
        new CronPreset("每隔一分钟执行一次", "0 * * * * ?"),
        new CronPreset("每半个小时执行一次", "0 0,30 * * * ?"),
        new CronPreset("每正点执行一次", "0 0 * * * ?"),
        new CronPreset("每 10 秒执行一次", "0/10 * * * * ?"),
        new CronPreset("工作日每天 9 点执行", "0 0 9 ? * MON-FRI"),
        new CronPreset("每周一 9 点执行", "0 0 9 ? * MON"),
        new CronPreset("每周日 20 点执行", "0 0 20 ? * SUN"),
        new CronPreset("每月 1 号 0 点执行", "0 0 0 1 * ?"),
        new CronPreset("每月 15 号 9 点执行", "0 0 9 15 * ?"),
        new CronPreset("每月最后一天 23 点执行", "0 0 23 L * ?"),
        new CronPreset("每月第三个周五 18 点执行", "0 0 18 ? * FRI#3"),
        new CronPreset("每季度首日 0 点执行", "0 0 0 1 1,4,7,10 ?"),
    }.AsReadOnly();

    private static readonly IReadOnlyList<CronPreset> LinuxPresets = new List<CronPreset>(16)
    {
        new CronPreset("每天早晨 9 点执行", "0 9 * * *"),
        new CronPreset("每天晚上 19 点执行", "0 19 * * *"),
        new CronPreset("每天凌晨 0 点执行", "0 0 * * *"),
        new CronPreset("每天凌晨 0 点 10 分执行", "10 0 * * *"),
        new CronPreset("每隔一分钟执行一次", "* * * * *"),
        new CronPreset("每 5 分钟执行一次", "*/5 * * * *"),
        new CronPreset("每半个小时执行一次", "0,30 * * * *"),
        new CronPreset("每正点执行一次", "0 * * * *"),
        new CronPreset("工作日每天 9 点执行", "0 9 * * 1-5"),
        new CronPreset("每周一 9 点执行", "0 9 * * 1"),
        new CronPreset("每周日 20 点执行", "0 20 * * 0"),
        new CronPreset("每月 1 号 0 点执行", "0 0 1 * *"),
        new CronPreset("每季度首日 0 点执行", "0 0 1 1,4,7,10 *"),
        new CronPreset("每天 8 点到 12 点每小时执行", "0 8-12 * * *"),
        new CronPreset("别名 @daily（每天凌晨 0 点）", "@daily"),
        new CronPreset("别名 @hourly（每正点）", "@hourly"),
    }.AsReadOnly();

    /// <summary>按方言取常用表达式。</summary>
    public static IReadOnlyList<CronPreset> GetPresets(CronMode mode) =>
        mode == CronMode.Linux ? LinuxPresets : QuartzPresets;
}
