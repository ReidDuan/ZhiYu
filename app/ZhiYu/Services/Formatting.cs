namespace ZhiYu.Services;

public static class UiFormat
{
    public static string RelativeTime(DateTime utc)
    {
        var local = utc.ToLocalTime();
        var now = DateTime.Now;
        var span = now - local;
        if (span.TotalSeconds < 0) return local.ToString("M月d日 HH:mm");
        if (span.TotalMinutes < 1) return "刚刚";
        if (span.TotalHours < 1) return $"{(int)span.TotalMinutes} 分钟前";
        if (local.Date == now.Date) return $"今天 {local:HH:mm}";
        if (local.Date == now.Date.AddDays(-1)) return $"昨天 {local:HH:mm}";
        if (local.Year == now.Year) return local.ToString("M月d日");
        return local.ToString("yyyy年M月d日");
    }

    public static string LongDate(DateTime local) => local.ToString("M月d日 · dddd", new System.Globalization.CultureInfo("zh-CN"));

    public static string Greeting(int hour) => hour switch
    {
        >= 5 and < 11 => "早上好",
        >= 11 and < 14 => "中午好",
        >= 14 and < 18 => "下午好",
        _ => "晚上好"
    };
}
