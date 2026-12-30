namespace ZhiYu.Services;

/// <summary>跨页面 Toast 通知。</summary>
public sealed class UiService
{
    public event Action<string>? ToastRequested;

    public void Toast(string message)
    {
        if (!string.IsNullOrWhiteSpace(message))
            ToastRequested?.Invoke(message);
    }
}
