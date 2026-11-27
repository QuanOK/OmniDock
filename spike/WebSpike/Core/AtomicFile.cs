// Nguồn: MultiDepLao src/MultiDepLao.Core/AtomicFile.cs (GPL-3.0)
using System.Collections.Concurrent;
using System.IO;
using System.Text;

namespace WebSpike.Core;

/// <summary>Ghi tệp nguyên tử: ghi tệp tạm riêng rồi đổi tên đè lên tệp đích.</summary>
public static class AtomicFile
{
    private const int Attempts = 6;
    private const int RetryDelayMs = 25;

    private static readonly ConcurrentDictionary<string, object> Locks = new(StringComparer.OrdinalIgnoreCase);

    public static void WriteAllText(string target, string content)
    {
        var fullTarget = Path.GetFullPath(target);
        var dir = Path.GetDirectoryName(fullTarget);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        lock (Locks.GetOrAdd(fullTarget, _ => new object()))
        {
            var tmp = $"{fullTarget}.{Guid.NewGuid():N}.tmp";
            try
            {
                File.WriteAllText(tmp, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
                for (int attempt = 1; ; attempt++)
                {
                    try
                    {
                        File.Move(tmp, fullTarget, overwrite: true);
                        return;
                    }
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
