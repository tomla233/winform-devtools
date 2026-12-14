namespace DevTools.Services;

/// <summary>Cron 表达式方言。</summary>
public enum CronMode
{
    /// <summary>Quartz：6 位（秒 分 时 日 月 周）或 7 位（含年），支持 ?、L、W、#。</summary>
    Quartz,

    /// <summary>Linux crontab：5 位（分 时 日 月 周），支持 @daily 等别名，不支持 ?、L、W、#。</summary>
    Linux,
}
