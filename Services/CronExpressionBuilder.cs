namespace DevTools.Services;

/// <summary>执行频率。</summary>
public enum CronFrequency
{
    /// <summary>每分钟执行。</summary>
    EveryMinute,

    /// <summary>每小时执行（指定分钟）。</summary>
    EveryHour,

    /// <summary>每天执行（指定时分）。</summary>
    EveryDay,

    /// <summary>每周执行（指定星期与时分）。</summary>
    EveryWeek,

    /// <summary>每月执行（指定日期与时分）。</summary>
    EveryMonth,
}

/// <summary>根据执行频率与时间参数生成 Cron 表达式（支持 Quartz 与 Linux 两种方言）。</summary>
public static class CronExpressionBuilder
{
    private const int MinHour = 0;
    private const int MaxHour = 23;
    private const int MinMinute = 0;
    private const int MaxMinute = 59;
    private const int MinDay = 1;
    private const int MaxDay = 31;
    private const int MinWeekday = 1;
    private const int MaxWeekday = 7;
    private const int LinuxSunday = 0;

    /// <summary>Quartz 星期名，下标 0 对应周一。</summary>
    private static readonly string[] QuartzDayNames = { "MON", "TUE", "WED", "THU", "FRI", "SAT", "SUN" };

    /// <summary>按频率生成表达式；参数不在使用范围内时返回 false 并给出原因。</summary>
    public static bool TryBuild(
        CronMode mode,
        CronFrequency frequency,
        int hour,
        int minute,
        int weekday,
        int dayOfMonth,
        out string expression,
        out string error)
    {
        expression = string.Empty;
        error = string.Empty;

        if (frequency != CronFrequency.EveryMinute && (minute < MinMinute || minute > MaxMinute))
        {
            error = "分钟需在 " + MinMinute + "-" + MaxMinute + " 之间。";
            return false;
        }

        if ((frequency == CronFrequency.EveryDay || frequency == CronFrequency.EveryWeek ||
             frequency == CronFrequency.EveryMonth) && (hour < MinHour || hour > MaxHour))
        {
            error = "小时需在 " + MinHour + "-" + MaxHour + " 之间。";
            return false;
        }

        if (frequency == CronFrequency.EveryWeek && (weekday < MinWeekday || weekday > MaxWeekday))
        {
            error = "星期需在 " + MinWeekday + "（周一）-" + MaxWeekday + "（周日）之间。";
            return false;
        }

        if (frequency == CronFrequency.EveryMonth && (dayOfMonth < MinDay || dayOfMonth > MaxDay))
        {
            error = "日期需在 " + MinDay + "-" + MaxDay + " 之间。";
            return false;
        }

        switch (frequency)
        {
            case CronFrequency.EveryMinute:
                expression = mode == CronMode.Quartz ? "0 * * * * ?" : "* * * * *";
                return true;
            case CronFrequency.EveryHour:
                expression = mode == CronMode.Quartz
                    ? "0 " + minute + " * * * ?"
                    : minute + " * * * *";
                return true;
            case CronFrequency.EveryDay:
                expression = mode == CronMode.Quartz
                    ? "0 " + minute + " " + hour + " * * ?"
                    : minute + " " + hour + " * * *";
                return true;
            case CronFrequency.EveryWeek:
                expression = mode == CronMode.Quartz
                    ? "0 " + minute + " " + hour + " ? * " + QuartzDayNames[weekday - 1]
                    : minute + " " + hour + " * * " + ToLinuxWeekday(weekday);
                return true;
            case CronFrequency.EveryMonth:
                expression = mode == CronMode.Quartz
                    ? "0 " + minute + " " + hour + " " + dayOfMonth + " * ?"
                    : minute + " " + hour + " " + dayOfMonth + " * *";
                return true;
            default:
                error = "不支持的执行频率。";
                return false;
        }
    }

    /// <summary>界面星期（1=周一 ... 7=周日）转 Linux 周字段取值（0 为周日）。</summary>
    private static int ToLinuxWeekday(int weekday) => weekday == MaxWeekday ? LinuxSunday : weekday;
}
