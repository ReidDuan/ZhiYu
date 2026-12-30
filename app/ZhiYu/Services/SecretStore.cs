namespace ZhiYu.Services;

/// <summary>
/// API Key 只写入系统安全存储（Android Keystore 支持的 EncryptedSharedPreferences）。
/// 内存缓存仅用于当前进程；不会写入状态 JSON、导出文件或日志。
/// </summary>
public sealed class SecretStore
{
    private const string Prefix = "zhiyu.provider.key.";
    private readonly Dictionary<string, string> _memory = new(StringComparer.Ordinal);

    public async Task<string?> GetAsync(string providerId)
    {
        if (string.IsNullOrWhiteSpace(providerId)) return null;
        if (_memory.TryGetValue(providerId, out var cached)) return cached;
        try
        {
            var value = await SecureStorage.Default.GetAsync(Prefix + providerId);
            if (!string.IsNullOrEmpty(value))
            {
                _memory[providerId] = value;
                return value;
            }
        }
        catch
        {
            // 安全存储不可用时按未配置处理。
        }
        return null;
    }

    /// <summary>返回 false 表示系统安全存储写入失败，此时密钥只在本次运行的内存中有效。</summary>
    public async Task<bool> SetAsync(string providerId, string apiKey)
    {
        if (string.IsNullOrWhiteSpace(providerId)) return false;
        _memory[providerId] = apiKey;
        try
        {
            await SecureStorage.Default.SetAsync(Prefix + providerId, apiKey);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public void Remove(string providerId)
    {
        if (string.IsNullOrWhiteSpace(providerId)) return;
        _memory.Remove(providerId);
        try { SecureStorage.Default.Remove(Prefix + providerId); } catch { }
    }

    /// <summary>仅清理持久化存储，不触碰内存缓存；用于启动后在后台清除已下线的旧模型密钥。</summary>
    public void RemovePersisted(string providerId)
    {
        if (string.IsNullOrWhiteSpace(providerId)) return;
        try { SecureStorage.Default.Remove(Prefix + providerId); } catch { }
    }

    public void ClearMemory() => _memory.Clear();
}
