using Android.Views;

namespace ZhiYu.Services;

/// <summary>同步 Android 状态栏图标的明暗，避免深色主题下时间、电量图标仍是深色。</summary>
public static class SystemUiHelper
{
    public static void SetDarkTheme(bool dark)
    {
        try
        {
            var activity = Platform.CurrentActivity;
            var window = activity?.Window;
            if (window is null) return;
            MainThread.BeginInvokeOnMainThread(() =>
            {
                try
                {
                    if (OperatingSystem.IsAndroidVersionAtLeast(30))
                    {
                        var controller = window.InsetsController;
                        if (controller is not null)
                        {
                            var mask = (int)WindowInsetsControllerAppearance.LightStatusBars;
                            controller.SetSystemBarsAppearance(dark ? 0 : mask, mask);
                        }
                    }
                    else
                    {
                        var decor = window.DecorView;
                        var flags = decor.SystemUiFlags;
                        flags = dark ? flags & ~SystemUiFlags.LightStatusBar : flags | SystemUiFlags.LightStatusBar;
                        decor.SystemUiFlags = flags;
                    }
                }
                catch
                {
                    // 状态栏外观同步失败不影响应用功能。
                }
            });
        }
        catch
        {
            // ignore
        }
    }
}
