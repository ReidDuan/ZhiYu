using ZhiYu.Models;

namespace ZhiYu.Services;

/// <summary>
/// 聊天图片的本地文件仓库：只读写应用私有目录 chat-images/，图片内容不进入状态文件、日志或导出数据。
/// 每个 ChatImage 仅持久化元数据，DataUrl 只在内存中按需加载并缓存。
/// </summary>
public sealed class ImageStore
{
    public const string FolderName = "chat-images";
    public const int MaxImageBytes = 12 * 1024 * 1024;
    private const int MaxCacheEntries = 96;

    private static readonly string[] AllowedMimes = ["image/jpeg", "image/png", "image/webp", "image/gif"];

    private readonly object _cacheLock = new();
    private readonly Dictionary<string, string> _cache = new(StringComparer.Ordinal);
    private readonly Queue<string> _cacheOrder = new();
    private readonly SemaphoreSlim _ioGate = new(1, 1);
    private readonly string _directory;

    public ImageStore()
    {
        _directory = Path.Combine(FileSystem.AppDataDirectory, FolderName);
    }

    public string DirectoryPath => _directory;

    /// <summary>把 data URL 解码成文件写入 chat-images/，返回只含元数据（及内存 DataUrl）的 ChatImage。</summary>
    public async Task<ChatImage> SaveAsync(string dataUrl, int width = 0, int height = 0, CancellationToken ct = default)
    {
        if (!TryDecodeDataUrl(dataUrl, out var mime, out var bytes))
            throw new InvalidOperationException("图片数据无效，无法保存。");
        if (bytes.Length == 0)
            throw new InvalidOperationException("图片内容为空，无法保存。");
        if (bytes.Length > MaxImageBytes)
            throw new InvalidOperationException("图片过大，无法保存。");

        var fileName = Ids.New() + ExtensionFor(mime);
        Directory.CreateDirectory(_directory);
        var path = Path.Combine(_directory, fileName);
        await File.WriteAllBytesAsync(path, bytes, ct);

        if (width <= 0 || height <= 0)
        {
            if (TryReadDimensions(bytes, mime, out var w, out var h))
            {
                width = w;
                height = h;
            }
        }

        var normalized = "data:" + mime + ";base64," + Convert.ToBase64String(bytes);
        lock (_cacheLock) CacheSet(fileName, normalized);

        return new ChatImage
        {
            Id = Ids.New(),
            FileName = fileName,
            MimeType = mime,
            Width = Math.Max(0, width),
            Height = Math.Max(0, height),
            SizeBytes = bytes.Length,
            DataUrl = normalized
        };
    }

    /// <summary>读取图片为 data URL：优先使用对象上的内存值，其次内存缓存，最后才读磁盘文件。</summary>
    public async Task<string?> GetDataUrlAsync(ChatImage? image)
    {
        if (image is null) return null;
        if (IsImageDataUrl(image.DataUrl))
        {
            if (!string.IsNullOrWhiteSpace(image.FileName))
            {
                lock (_cacheLock) CacheSet(image.FileName, image.DataUrl!);
            }
            return image.DataUrl;
        }

        var fileName = image.FileName;
        if (string.IsNullOrWhiteSpace(fileName)) return null;

        lock (_cacheLock)
        {
            if (_cache.TryGetValue(fileName, out var cached))
            {
                image.DataUrl = cached;
                return cached;
            }
        }

        await _ioGate.WaitAsync();
        try
        {
            lock (_cacheLock)
            {
                if (_cache.TryGetValue(fileName, out var cached))
                {
                    image.DataUrl = cached;
                    return cached;
                }
            }

            var path = ResolvePath(fileName);
            if (path is null || !File.Exists(path)) return null;
            var bytes = await File.ReadAllBytesAsync(path);
            if (bytes.Length == 0) return null;

            var mime = NormalizeMime(image.MimeType);
            var url = "data:" + mime + ";base64," + Convert.ToBase64String(bytes);
            image.DataUrl = url;
            lock (_cacheLock) CacheSet(fileName, url);
            return url;
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
        finally
        {
            _ioGate.Release();
        }
    }

    /// <summary>为会话中所有尚未加载的图片恢复内存 DataUrl（用于历史消息显示与重试发送）。</summary>
    public async Task PopulateAsync(Conversation? conversation)
    {
        if (conversation?.Messages is null) return;
        foreach (var message in conversation.Messages)
        {
            if (message?.Images is null || message.Images.Count == 0) continue;
            foreach (var image in message.Images)
            {
                if (image is null) continue;
                if (IsImageDataUrl(image.DataUrl)) continue;
                await GetDataUrlAsync(image);
            }
        }
    }

    public Task DeleteAsync(ChatImage? image) =>
        DeleteRangeAsync(image is null ? [] : [image]);

    /// <summary>删除图片文件与缓存；文件已被清理或删除失败时静默忽略。</summary>
    public Task DeleteRangeAsync(IEnumerable<ChatImage?>? images)
    {
        if (images is null) return Task.CompletedTask;
        foreach (var image in images)
        {
            if (image is null || string.IsNullOrWhiteSpace(image.FileName)) continue;
            var fileName = image.FileName;
            lock (_cacheLock) CacheRemove(fileName);
            image.DataUrl = null;

            var path = ResolvePath(fileName);
            if (path is null) continue;
            try
            {
                if (File.Exists(path)) File.Delete(path);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        return Task.CompletedTask;
    }

    /// <summary>清空整个 chat-images 目录（重置全部数据时使用）。</summary>
    public Task ClearAsync()
    {
        lock (_cacheLock)
        {
            _cache.Clear();
            _cacheOrder.Clear();
        }
        try
        {
            if (Directory.Exists(_directory)) Directory.Delete(_directory, recursive: true);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return Task.CompletedTask;
    }

    // ---------- 内部工具 ----------

    private static string ExtensionFor(string mime) => mime switch
    {
        "image/png" => ".png",
        "image/webp" => ".webp",
        "image/gif" => ".gif",
        _ => ".jpg"
    };

    private static string NormalizeMime(string? mime)
    {
        var m = (mime ?? "").Trim().ToLowerInvariant();
        return AllowedMimes.Contains(m) ? m : "image/jpeg";
    }

    private static bool IsImageDataUrl(string? value) =>
        !string.IsNullOrWhiteSpace(value)
        && value.TrimStart().StartsWith("data:image/", StringComparison.OrdinalIgnoreCase)
        && value.Contains(";base64,", StringComparison.OrdinalIgnoreCase);

    /// <summary>只接受位于 chat-images/ 下的单层随机文件名，避免路径穿越或误删其他文件。</summary>
    private string? ResolvePath(string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName)) return null;
        var name = fileName.Trim();
        if (name != Path.GetFileName(name)) return null;
        if (name.Contains('/') || name.Contains('\\')) return null;
        if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return null;
        var ext = Path.GetExtension(name).ToLowerInvariant();
        if (ext is not (".jpg" or ".jpeg" or ".png" or ".webp" or ".gif")) return null;
        return Path.Combine(_directory, name);
    }

    private void CacheSet(string fileName, string dataUrl)
    {
        if (!_cache.ContainsKey(fileName))
        {
            _cacheOrder.Enqueue(fileName);
            while (_cache.Count >= MaxCacheEntries && _cacheOrder.Count > 0)
            {
                var oldest = _cacheOrder.Dequeue();
                _cache.Remove(oldest);
            }
        }
        _cache[fileName] = dataUrl;
    }

    private void CacheRemove(string fileName)
    {
        _cache.Remove(fileName);
        while (_cacheOrder.Count > 0)
        {
            var head = _cacheOrder.Peek();
            if (_cache.ContainsKey(head)) break;
            _cacheOrder.Dequeue();
        }
    }

    private static bool TryDecodeDataUrl(string? dataUrl, out string mime, out byte[] bytes)
    {
        mime = "image/jpeg";
        bytes = [];
        if (string.IsNullOrWhiteSpace(dataUrl)) return false;
        var value = dataUrl.Trim();
        if (!value.StartsWith("data:", StringComparison.OrdinalIgnoreCase)) return false;
        var comma = value.IndexOf(',');
        if (comma <= 5) return false;

        var header = value[5..comma];
        var parts = header.Split(';');
        if (parts.Length < 2 || !parts[^1].Trim().Equals("base64", StringComparison.OrdinalIgnoreCase)) return false;
        var rawMime = parts[0].Trim().ToLowerInvariant();
        if (!AllowedMimes.Contains(rawMime)) return false;

        var payload = value[(comma + 1)..];
        // 12 MB 原始上限对应的 base64 长度，提前拒绝明显超限的输入。
        if (payload.Length > MaxImageBytes * 4L / 3L + 16) return false;
        try
        {
            bytes = Convert.FromBase64String(payload);
        }
        catch (FormatException)
        {
            return false;
        }
        if (bytes.Length == 0) return false;
        mime = rawMime;
        return true;
    }

    private static bool TryReadDimensions(byte[] bytes, string mime, out int width, out int height)
    {
        width = 0;
        height = 0;
        try
        {
            return mime switch
            {
                "image/jpeg" => TryReadJpegSize(bytes, out width, out height),
                "image/png" => TryReadPngSize(bytes, out width, out height),
                "image/gif" => TryReadGifSize(bytes, out width, out height),
                _ => false
            };
        }
        catch
        {
            return false;
        }
    }

    private static bool TryReadJpegSize(byte[] b, out int width, out int height)
    {
        width = 0;
        height = 0;
        if (b.Length < 4 || b[0] != 0xFF || b[1] != 0xD8) return false;
        var i = 2;
        while (i + 3 < b.Length)
        {
            if (b[i] != 0xFF) { i++; continue; }
            while (i < b.Length && b[i] == 0xFF) i++;
            if (i >= b.Length) break;
            var marker = b[i++];
            if (marker == 0xD8 || marker == 0x01 || (marker >= 0xD0 && marker <= 0xD7)) continue;
            if (marker == 0xD9 || marker == 0xDA) break;
            if (i + 1 >= b.Length) break;
            var len = (b[i] << 8) | b[i + 1];
            if (len < 2 || i + len > b.Length) break;
            if (marker is >= 0xC0 and <= 0xCF && marker is not 0xC4 and not 0xC8 and not 0xCC)
            {
                if (len < 7) break;
                height = (b[i + 3] << 8) | b[i + 4];
                width = (b[i + 5] << 8) | b[i + 6];
                return width > 0 && height > 0;
            }
            i += len;
        }
        return false;
    }

    private static bool TryReadPngSize(byte[] b, out int width, out int height)
    {
        width = 0;
        height = 0;
        if (b.Length < 24) return false;
        if (b[0] != 0x89 || b[1] != 0x50 || b[2] != 0x4E || b[3] != 0x47) return false;
        width = (b[16] << 24) | (b[17] << 16) | (b[18] << 8) | b[19];
        height = (b[20] << 24) | (b[21] << 16) | (b[22] << 8) | b[23];
        return width > 0 && height > 0;
    }

    private static bool TryReadGifSize(byte[] b, out int width, out int height)
    {
        width = 0;
        height = 0;
        if (b.Length < 10) return false;
        if (b[0] != (byte)'G' || b[1] != (byte)'I' || b[2] != (byte)'F') return false;
        width = b[6] | (b[7] << 8);
        height = b[8] | (b[9] << 8);
        return width > 0 && height > 0;
    }
}
