using System;
using System.Collections.Generic;

namespace DevTools.Services;

/// <summary>Cron 表达式解析结果。</summary>
public sealed class CronParseResult
{
    private CronParseResult(CronExpression? expression, string error)
    {
        Expression = expression;
        Error = error;
    }

    public bool Success => Expression is not null;

    public CronExpression? Expression { get; }

    /// <summary>不合法原因，成功时为空字符串。</summary>
    public string Error { get; }

    public static CronParseResult Ok(CronExpression expression) => new CronParseResult(expression, string.Empty);

    public static CronParseResult Fail(string error) => new CronParseResult(null, error);
}

/// <summary>
/// Cron 表达式：支持 Quartz（6 位：秒 分 时 日 月 周；7 位含年）与 Linux（5 位：分 时 日 月 周）两种方言。
/// 通用语法为 * ? , - / 与月份、星期英文名；Quartz 额外支持日字段的 L、W、LW 与周字段的 L、#；
/// Linux 额外支持 @yearly/@annually/@monthly/@weekly/@daily/@midnight/@hourly 别名。
/// </summary>
public sealed class CronExpression
{
    private const int QuartzFieldCountWithoutYear = 6;
    private const int QuartzFieldCountWithYear = 7;
    private const int LinuxFieldCount = 5;
    private const int MaxSearchYears = 20;
    private const int MinYear = 1970;
    private const int MaxYear = 2099;
    private const int MaxNthWeekday = 5;
    private const int SaturdayValue = 7;
    private const int SundayValue = 1;
    private const int LinuxSundayValue = 0;
    private const int LinuxSaturdayValue = 7;

    private static readonly string[] MonthNames =
    {
        "JAN", "FEB", "MAR", "APR", "MAY", "JUN", "JUL", "AUG", "SEP", "OCT", "NOV", "DEC",
    };

    private static readonly string[] DayNames = { "SUN", "MON", "TUE", "WED", "THU", "FRI", "SAT" };

    private static readonly Dictionary<string, string> LinuxAliases =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["@yearly"] = "0 0 1 1 *",
            ["@annually"] = "0 0 1 1 *",
            ["@monthly"] = "0 0 1 * *",
            ["@weekly"] = "0 0 * * 0",
            ["@daily"] = "0 0 * * *",
            ["@midnight"] = "0 0 * * *",
            ["@hourly"] = "0 * * * *",
        };

    private readonly SortedSet<int> _seconds;
    private readonly SortedSet<int> _minutes;
    private readonly SortedSet<int> _hours;
    private readonly SortedSet<int> _daysOfMonth;
    private readonly SortedSet<int> _months;
    private readonly SortedSet<int> _daysOfWeek;
    private readonly SortedSet<int> _years;
    private readonly SortedSet<int> _nearestWeekdays;
    private readonly List<KeyValuePair<int, int>> _nthWeekdays;
    private readonly bool _hasYearField;
    private readonly bool _useDayOfMonth;
    private readonly bool _dayOfMonthRestricted;
    private readonly bool _dayOfWeekRestricted;
    private readonly bool _lastDayOfMonth;
    private readonly bool _lastWeekdayOfMonth;
    private readonly int _lastWeekdayOfWeek;

    private CronExpression(
        CronMode mode,
        SortedSet<int> seconds,
        SortedSet<int> minutes,
        SortedSet<int> hours,
        SortedSet<int> daysOfMonth,
        SortedSet<int> months,
        SortedSet<int> daysOfWeek,
        SortedSet<int> years,
        SortedSet<int> nearestWeekdays,
        List<KeyValuePair<int, int>> nthWeekdays,
        bool hasYearField,
        bool useDayOfMonth,
        bool dayOfMonthRestricted,
        bool dayOfWeekRestricted,
        bool lastDayOfMonth,
        bool lastWeekdayOfMonth,
        int lastWeekdayOfWeek)
    {
        Mode = mode;
        _seconds = seconds;
        _minutes = minutes;
        _hours = hours;
        _daysOfMonth = daysOfMonth;
        _months = months;
        _daysOfWeek = daysOfWeek;
        _years = years;
        _nearestWeekdays = nearestWeekdays;
        _nthWeekdays = nthWeekdays;
        _hasYearField = hasYearField;
        _useDayOfMonth = useDayOfMonth;
        _dayOfMonthRestricted = dayOfMonthRestricted;
        _dayOfWeekRestricted = dayOfWeekRestricted;
        _lastDayOfMonth = lastDayOfMonth;
        _lastWeekdayOfMonth = lastWeekdayOfMonth;
        _lastWeekdayOfWeek = lastWeekdayOfWeek;
    }

    /// <summary>解析时使用的方言。</summary>
    public CronMode Mode { get; }

    /// <summary>以 Quartz 方言解析 Cron 表达式。</summary>
    public static CronParseResult Parse(string? text) => Parse(text, CronMode.Quartz);

    /// <summary>按指定方言解析 Cron 表达式。</summary>
    public static CronParseResult Parse(string? text, CronMode mode)
    {
        if (text is null || string.IsNullOrWhiteSpace(text))
        {
            return CronParseResult.Fail("表达式不能为空。");
        }

        var trimmed = text.Trim();
        if (mode == CronMode.Linux)
        {
            trimmed = ExpandLinuxAlias(trimmed);
        }

        var fields = trimmed.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
        if (mode == CronMode.Quartz && fields.Length != QuartzFieldCountWithoutYear && fields.Length != QuartzFieldCountWithYear)
        {
            return CronParseResult.Fail(
                "Quartz 表达式需要 6 位（秒 分 时 日 月 周）或 7 位（含年），当前为 " + fields.Length + " 位。");
        }

        if (mode == CronMode.Linux && fields.Length != LinuxFieldCount)
        {
            return CronParseResult.Fail(
                "Linux 表达式需要 5 位（分 时 日 月 周），当前为 " + fields.Length + " 位。");
        }

        return mode == CronMode.Quartz ? ParseQuartz(fields) : ParseLinux(fields);
    }

    /// <summary>计算 from 之后（不含 from）最近的 count 次执行时间。</summary>
    public IReadOnlyList<DateTime> GetNextOccurrences(DateTime from, int count)
    {
        var result = new List<DateTime>(count);
        if (count <= 0)
        {
            return result;
        }

        var startDay = from.Date;
        var limitDay = startDay.AddYears(MaxSearchYears);
        for (var day = startDay; day <= limitDay && result.Count < count; day = day.AddDays(1))
        {
            if (!MatchesDate(day))
            {
                continue;
            }

            foreach (var hour in _hours)
            {
                if (day == startDay && hour < from.Hour)
                {
                    continue;
                }

                foreach (var minute in _minutes)
                {
                    if (day == startDay && hour == from.Hour && minute < from.Minute)
                    {
                        continue;
                    }

                    foreach (var second in _seconds)
                    {
                        if (day == startDay && hour == from.Hour && minute == from.Minute && second <= from.Second)
                        {
                            continue;
                        }

                        result.Add(new DateTime(day.Year, day.Month, day.Day, hour, minute, second));
                        if (result.Count >= count)
                        {
                            return result;
                        }
                    }
                }
            }
        }

        return result;
    }

    private static string ExpandLinuxAlias(string text)
    {
        return LinuxAliases.TryGetValue(text, out var expanded) ? expanded : text;
    }

    private static CronParseResult ParseQuartz(string[] fields)
    {
        var dayOfMonthIsQuestion = fields[3] == "?";
        var dayOfWeekIsQuestion = fields[5] == "?";
        if (dayOfMonthIsQuestion == dayOfWeekIsQuestion)
        {
            return CronParseResult.Fail("日（第 4 位）与周（第 6 位）字段必须且只能有一个使用 '?'。");
        }

        for (var i = 0; i < fields.Length; i++)
        {
            if (i != 3 && i != 5 && fields[i].IndexOf('?') >= 0)
            {
                return CronParseResult.Fail("'?' 只能出现在日字段或周字段。");
            }
        }

        if (!TryParseSimpleField(fields[0], 0, 59, null, 1, out var seconds, out var error))
        {
            return CronParseResult.Fail("秒字段有误：" + error);
        }

        if (!TryParseSimpleField(fields[1], 0, 59, null, 1, out var minutes, out error))
        {
            return CronParseResult.Fail("分字段有误：" + error);
        }

        if (!TryParseSimpleField(fields[2], 0, 23, null, 1, out var hours, out error))
        {
            return CronParseResult.Fail("时字段有误：" + error);
        }

        if (!TryParseSimpleField(fields[4], 1, 12, MonthNames, 1, out var months, out error))
        {
            return CronParseResult.Fail("月字段有误：" + error);
        }

        var daysOfMonth = new SortedSet<int>();
        var nearestWeekdays = new SortedSet<int>();
        var lastDayOfMonth = false;
        var lastWeekdayOfMonth = false;
        if (!dayOfMonthIsQuestion)
        {
            if (!TryParseDayOfMonthField(fields[3], CronMode.Quartz, daysOfMonth, nearestWeekdays,
                ref lastDayOfMonth, ref lastWeekdayOfMonth, out error))
            {
                return CronParseResult.Fail("日字段有误：" + error);
            }
        }

        var daysOfWeek = new SortedSet<int>();
        var nthWeekdays = new List<KeyValuePair<int, int>>(4);
        var lastWeekdayOfWeek = 0;
        if (!dayOfWeekIsQuestion)
        {
            if (!TryParseDayOfWeekField(fields[5], CronMode.Quartz, daysOfWeek, nthWeekdays, ref lastWeekdayOfWeek, out error))
            {
                return CronParseResult.Fail("周字段有误：" + error);
            }
        }

        var hasYearField = fields.Length == QuartzFieldCountWithYear;
        var years = new SortedSet<int>();
        if (hasYearField && !TryParseSimpleField(fields[6], MinYear, MaxYear, null, 1, out years, out error))
        {
            return CronParseResult.Fail("年字段有误：" + error);
        }

        return CronParseResult.Ok(new CronExpression(
            CronMode.Quartz,
            seconds,
            minutes,
            hours,
            daysOfMonth,
            months,
            daysOfWeek,
            years,
            nearestWeekdays,
            nthWeekdays,
            hasYearField,
            !dayOfMonthIsQuestion,
            !dayOfMonthIsQuestion,
            !dayOfWeekIsQuestion,
            lastDayOfMonth,
            lastWeekdayOfMonth,
            lastWeekdayOfWeek));
    }

    private static CronParseResult ParseLinux(string[] fields)
    {
        foreach (var field in fields)
        {
            if (field.IndexOf('?') >= 0)
            {
                return CronParseResult.Fail("Linux 表达式不支持 '?'，不限定的字段请使用 '*'。");
            }
        }

        if (!TryParseSimpleField(fields[0], 0, 59, null, 1, out var minutes, out var error))
        {
            return CronParseResult.Fail("分字段有误：" + error);
        }

        if (!TryParseSimpleField(fields[1], 0, 23, null, 1, out var hours, out error))
        {
            return CronParseResult.Fail("时字段有误：" + error);
        }

        var daysOfMonth = new SortedSet<int>();
        var nearestWeekdays = new SortedSet<int>();
        var lastDayOfMonth = false;
        var lastWeekdayOfMonth = false;
        if (!TryParseDayOfMonthField(fields[2], CronMode.Linux, daysOfMonth, nearestWeekdays,
            ref lastDayOfMonth, ref lastWeekdayOfMonth, out error))
        {
            return CronParseResult.Fail("日字段有误：" + error);
        }

        if (!TryParseSimpleField(fields[3], 1, 12, MonthNames, 1, out var months, out error))
        {
            return CronParseResult.Fail("月字段有误：" + error);
        }

        var daysOfWeek = new SortedSet<int>();
        var nthWeekdays = new List<KeyValuePair<int, int>>(4);
        var lastWeekdayOfWeek = 0;
        if (!TryParseDayOfWeekField(fields[4], CronMode.Linux, daysOfWeek, nthWeekdays, ref lastWeekdayOfWeek, out error))
        {
            return CronParseResult.Fail("周字段有误：" + error);
        }

        var seconds = new SortedSet<int> { 0 };
        return CronParseResult.Ok(new CronExpression(
            CronMode.Linux,
            seconds,
            minutes,
            hours,
            daysOfMonth,
            months,
            daysOfWeek,
            new SortedSet<int>(),
            nearestWeekdays,
            nthWeekdays,
            false,
            false,
            fields[2] != "*",
            fields[4] != "*",
            lastDayOfMonth,
            lastWeekdayOfMonth,
            lastWeekdayOfWeek));
    }

    private bool MatchesDate(DateTime date)
    {
        if (!_months.Contains(date.Month))
        {
            return false;
        }

        if (_hasYearField && !_years.Contains(date.Year))
        {
            return false;
        }

        if (Mode == CronMode.Quartz)
        {
            return _useDayOfMonth ? MatchesDayOfMonth(date) : MatchesDayOfWeek(date);
        }

        // Linux：日与周均受限时取并集，仅一方受限时按该方匹配，均不受限时任意日期。
        if (_dayOfMonthRestricted && _dayOfWeekRestricted)
        {
            return MatchesDayOfMonth(date) || MatchesDayOfWeek(date);
        }

        if (_dayOfMonthRestricted)
        {
            return MatchesDayOfMonth(date);
        }

        return !_dayOfWeekRestricted || MatchesDayOfWeek(date);
    }

    private bool MatchesDayOfMonth(DateTime date)
    {
        if (_lastDayOfMonth && date.Day == DateTime.DaysInMonth(date.Year, date.Month))
        {
            return true;
        }

        if (_lastWeekdayOfMonth && date == GetLastWeekdayOfMonth(date.Year, date.Month))
        {
            return true;
        }

        foreach (var day in _nearestWeekdays)
        {
            if (GetNearestWeekday(date.Year, date.Month, day) == date)
            {
                return true;
            }
        }

        return _daysOfMonth.Contains(date.Day);
    }

    private bool MatchesDayOfWeek(DateTime date)
    {
        var dayOfWeek = (int)date.DayOfWeek + 1;
        foreach (var pair in _nthWeekdays)
        {
            if (dayOfWeek == pair.Key && (date.Day - 1) / 7 + 1 == pair.Value)
            {
                return true;
            }
        }

        if (_lastWeekdayOfWeek > 0 && dayOfWeek == _lastWeekdayOfWeek && date.AddDays(7).Month != date.Month)
        {
            return true;
        }

        return _daysOfWeek.Contains(dayOfWeek);
    }

    private static DateTime GetLastWeekdayOfMonth(int year, int month)
    {
        var date = new DateTime(year, month, DateTime.DaysInMonth(year, month));
        switch (date.DayOfWeek)
        {
            case DayOfWeek.Saturday:
                return date.AddDays(-1);
            case DayOfWeek.Sunday:
                return date.AddDays(-2);
            default:
                return date;
        }
    }

    private static DateTime GetNearestWeekday(int year, int month, int day)
    {
        var daysInMonth = DateTime.DaysInMonth(year, month);
        var targetDay = day > daysInMonth ? daysInMonth : day;
        var date = new DateTime(year, month, targetDay);
        switch (date.DayOfWeek)
        {
            case DayOfWeek.Saturday:
                return targetDay == 1 ? date.AddDays(2) : date.AddDays(-1);
            case DayOfWeek.Sunday:
                return targetDay == daysInMonth ? date.AddDays(-2) : date.AddDays(1);
            default:
                return date;
        }
    }

    private static bool TryParseDayOfMonthField(
        string field,
        CronMode mode,
        SortedSet<int> values,
        SortedSet<int> nearestWeekdays,
        ref bool lastDayOfMonth,
        ref bool lastWeekdayOfMonth,
        out string error)
    {
        error = string.Empty;
        foreach (var rawSegment in field.Split(','))
        {
            var segment = rawSegment.Trim();
            if (segment.Length == 0)
            {
                error = "存在空的字段片段。";
                return false;
            }

            if (mode == CronMode.Linux)
            {
                if (ContainsIgnoreCase(segment, "L") || ContainsIgnoreCase(segment, "W"))
                {
                    error = "Linux 日字段不支持 'L' 与 'W'。";
                    return false;
                }

                if (!TryParseSimpleSegment(segment, 1, 31, null, 1, values, out error))
                {
                    return false;
                }

                continue;
            }

            if (string.Equals(segment, "L", StringComparison.OrdinalIgnoreCase))
            {
                lastDayOfMonth = true;
                continue;
            }

            if (string.Equals(segment, "LW", StringComparison.OrdinalIgnoreCase))
            {
                lastWeekdayOfMonth = true;
                continue;
            }

            if (segment.Length > 1 && (segment[segment.Length - 1] == 'W' || segment[segment.Length - 1] == 'w'))
            {
                if (!int.TryParse(segment.Substring(0, segment.Length - 1), out var day))
                {
                    error = "'" + segment + "' 不是合法的 'W' 写法。";
                    return false;
                }

                if (day < 1 || day > 31)
                {
                    error = "'" + segment + "' 的日期超出 1-31 范围。";
                    return false;
                }

                nearestWeekdays.Add(day);
                continue;
            }

            if (!TryParseSimpleSegment(segment, 1, 31, null, 1, values, out error))
            {
                return false;
            }
        }

        return true;
    }

    private static bool TryParseDayOfWeekField(
        string field,
        CronMode mode,
        SortedSet<int> values,
        List<KeyValuePair<int, int>> nthWeekdays,
        ref int lastWeekdayOfWeek,
        out string error)
    {
        error = string.Empty;
        var min = mode == CronMode.Linux ? LinuxSundayValue : SundayValue;
        var max = mode == CronMode.Linux ? LinuxSaturdayValue : SaturdayValue;

        foreach (var rawSegment in field.Split(','))
        {
            var segment = rawSegment.Trim();
            if (segment.Length == 0)
            {
                error = "存在空的字段片段。";
                return false;
            }

            if (mode == CronMode.Linux)
            {
                if (segment.IndexOf('#') >= 0)
                {
                    error = "Linux 周字段不支持 '#'。";
                    return false;
                }

                if (ContainsIgnoreCase(segment, "L"))
                {
                    error = "Linux 周字段不支持 'L'。";
                    return false;
                }

                if (!TryParseSimpleSegment(segment, min, max, DayNames, 0, values, out error))
                {
                    return false;
                }

                continue;
            }

            var hashIndex = segment.IndexOf('#');
            if (hashIndex > 0)
            {
                if (!TryParseValue(segment.Substring(0, hashIndex), 1, 7, DayNames, 1, out var weekday, out error))
                {
                    return false;
                }

                if (!int.TryParse(segment.Substring(hashIndex + 1), out var nth) || nth < 1 || nth > MaxNthWeekday)
                {
                    error = "'" + segment + "' 的 '#' 序号需在 1-" + MaxNthWeekday + " 之间。";
                    return false;
                }

                nthWeekdays.Add(new KeyValuePair<int, int>(weekday, nth));
                continue;
            }

            if (string.Equals(segment, "L", StringComparison.OrdinalIgnoreCase))
            {
                lastWeekdayOfWeek = SaturdayValue;
                continue;
            }

            if (segment.Length > 1 && (segment[segment.Length - 1] == 'L' || segment[segment.Length - 1] == 'l'))
            {
                if (!TryParseValue(segment.Substring(0, segment.Length - 1), 1, 7, DayNames, 1, out var weekday, out error))
                {
                    return false;
                }

                lastWeekdayOfWeek = weekday;
                continue;
            }

            if (!TryParseSimpleSegment(segment, min, max, DayNames, 1, values, out error))
            {
                return false;
            }
        }

        if (mode == CronMode.Linux)
        {
            // Linux 周字段：0 与 7 均为周日，统一映射为内部 1（周日）起步。
            var mapped = new SortedSet<int>();
            foreach (var value in values)
            {
                mapped.Add(value == LinuxSundayValue || value == LinuxSaturdayValue ? SundayValue : value + 1);
            }

            values.Clear();
            foreach (var value in mapped)
            {
                values.Add(value);
            }
        }

        return true;
    }

    private static bool TryParseSimpleField(
        string field,
        int min,
        int max,
        string[]? names,
        int nameBase,
        out SortedSet<int> values,
        out string error)
    {
        values = new SortedSet<int>();
        error = string.Empty;
        foreach (var rawSegment in field.Split(','))
        {
            var segment = rawSegment.Trim();
            if (segment.Length == 0)
            {
                error = "存在空的字段片段。";
                return false;
            }

            if (!TryParseSimpleSegment(segment, min, max, names, nameBase, values, out error))
            {
                return false;
            }
        }

        if (values.Count == 0)
        {
            error = "字段未解析出任何有效值。";
            return false;
        }

        return true;
    }

    private static bool TryParseSimpleSegment(
        string segment,
        int min,
        int max,
        string[]? names,
        int nameBase,
        SortedSet<int> values,
        out string error)
    {
        error = string.Empty;

        var step = 1;
        var rangePart = segment;
        var slashIndex = segment.IndexOf('/');
        if (slashIndex >= 0)
        {
            rangePart = segment.Substring(0, slashIndex);
            var stepText = segment.Substring(slashIndex + 1);
            if (!int.TryParse(stepText, out step) || step <= 0)
            {
                error = "步长 '" + stepText + "' 不合法。";
                return false;
            }
        }

        int rangeStart;
        int rangeEnd;
        if (rangePart == "*" || rangePart == "?")
        {
            rangeStart = min;
            rangeEnd = max;
        }
        else
        {
            var dashIndex = rangePart.IndexOf('-');
            if (dashIndex > 0)
            {
                if (!TryParseValue(rangePart.Substring(0, dashIndex), min, max, names, nameBase, out rangeStart, out error) ||
                    !TryParseValue(rangePart.Substring(dashIndex + 1), min, max, names, nameBase, out rangeEnd, out error))
                {
                    return false;
                }
            }
            else
            {
                if (!TryParseValue(rangePart, min, max, names, nameBase, out rangeStart, out error))
                {
                    return false;
                }

                rangeEnd = slashIndex >= 0 ? max : rangeStart;
            }
        }

        if (rangeStart < min || rangeStart > max || rangeEnd < min || rangeEnd > max)
        {
            error = "取值超出 " + min + "-" + max + " 范围。";
            return false;
        }

        if (rangeStart > rangeEnd)
        {
            error = "起始值不能大于结束值。";
            return false;
        }

        for (var value = rangeStart; value <= rangeEnd; value += step)
        {
            values.Add(value);
        }

        return true;
    }

    private static bool TryParseValue(
        string token,
        int min,
        int max,
        string[]? names,
        int nameBase,
        out int value,
        out string error)
    {
        error = string.Empty;
        var text = token.Trim();

        if (names is not null)
        {
            for (var i = 0; i < names.Length; i++)
            {
                if (string.Equals(names[i], text, StringComparison.OrdinalIgnoreCase))
                {
                    value = i + nameBase;
                    return true;
                }
            }
        }

        if (!int.TryParse(text, out value))
        {
            error = "'" + text + "' 不是合法的数值。";
            return false;
        }

        if (value < min || value > max)
        {
            error = "'" + text + "' 超出 " + min + "-" + max + " 范围。";
            return false;
        }

        return true;
    }

    private static bool ContainsIgnoreCase(string text, string token) =>
        text.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0;
}
