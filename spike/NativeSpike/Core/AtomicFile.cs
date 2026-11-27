// Nguồn: MultiDepLao src/MultiDepLao.Core/AtomicFile.cs (GPL-3.0)
using System.Collections.Concurrent;

namespace NativeSpike.Core;

/// <summary>Ghi tệp "nguyên tử": ghi ra tệp tạm tên riêng rồi đổi tên đè lên tệp đích (thử lại khi tệp đích đang bị mở).</summary>
public static class AtomicFile
{
    internal const int Attempts = 6;
    internal const int RetryDelayMs = 25;

    private static readonly ConcurrentDictionary<string, object> Locks = new(StringComparer.OrdinalIgnoreCase);

    public static void WriteAllText(string target, string content)
    {
        lock (Locks.GetOrAdd(Path.GetFullPath(target), _ => new object()))
        {
            var tmp = $"{target}.{Guid.NewGuid():N}.tmp";
            try
            {
                File.WriteAllText(tmp, content);
                for (int attempt = 1; ; attempt++)
                {
                    try { File.Move(tmp, target, overwrite: true); return; }
                    catch (Exception e) when ((e is IOException or UnauthorizedAccessException) && attempt < Attempts)
                    {
                        Thread.Sleep(RetryDelayMs * attempt);
                    }
                }
            }
            finally
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { /* bỏ qua */ }
            }
        }
    }
}
