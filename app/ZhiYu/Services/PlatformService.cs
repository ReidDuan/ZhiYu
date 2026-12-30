namespace ZhiYu.Services;

/// <summary>剪贴板、系统分享等原生能力。</summary>
public sealed class PlatformService
{
    public async Task<bool> CopyTextAsync(string text)
    {
        try
        {
            await MainThread.InvokeOnMainThreadAsync(() => Clipboard.Default.SetTextAsync(text ?? ""));
            return true;
        }
        catch
        {
            return false;
        }
    }

    public async Task<bool> ShareFileAsync(string fileName, string content)
    {
        try
        {
            var dir = Path.Combine(FileSystem.CacheDirectory, "exports");
            Directory.CreateDirectory(dir);
            var path = Path.Combine(dir, fileName);
            await File.WriteAllTextAsync(path, content, new System.Text.UTF8Encoding(false));
            await MainThread.InvokeOnMainThreadAsync(async () =>
            {
                await Share.Default.RequestAsync(new ShareFileRequest
                {
                    Title = "导出知屿知识库",
                    File = new ShareFile(path, "application/json")
                });
            });
            return true;
        }
        catch
        {
            return false;
        }
    }

    public string AppVersion
    {
        get
        {
            try { return AppInfo.Current.VersionString; }
            catch { return "1.0.0"; }
        }
    }
}
