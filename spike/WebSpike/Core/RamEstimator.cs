// Nguồn: MultiDepLao src/MultiDepLao.Core/WebAccountLogic.cs (GPL-3.0) — hàm SplitRam
namespace WebSpike.Core;

public readonly record struct MemorySample(int ProcessCount, long PrivateBytes, long WorkingSetBytes)
{
    public double PrivateMb => PrivateBytes / (1024.0 * 1024.0);
    public double WorkingSetMb => WorkingSetBytes / (1024.0 * 1024.0);
}

/// <summary>Phân bổ RAM tiến trình WebView2 dùng chung (chế độ profile) cho từng tài khoản.</summary>
public static class RamEstimator
{
    /// <summary>
    /// Chia RAM tổng của WebView2 cho các tài khoản đang chạy: mỗi tài khoản nhận phần renderer riêng (own)
    /// cộng phần chia đều của phần chung (browser/GPU/utility và renderer không xác định được).
    /// Tổng các phần = total (phần dư cộng vào tài khoản đầu tiên).
    /// </summary>
    public static IReadOnlyDictionary<string, long> SplitRam(
        IReadOnlyList<string> accountIds,
        IReadOnlyDictionary<string, long> ownBytes,
        long totalBytes)
    {
        var result = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        if (accountIds.Count == 0) return result;

        long matched = 0;
        foreach (var id in accountIds)
        {
            if (ownBytes.TryGetValue(id, out var b) && b > 0)
                matched += b;
        }

        long shared = Math.Max(0, totalBytes - matched);
        long each = shared / accountIds.Count;
        long rest = shared - each * accountIds.Count;

        for (int i = 0; i < accountIds.Count; i++)
        {
            long mine = ownBytes.TryGetValue(accountIds[i], out var b) && b > 0 ? b : 0;
            result[accountIds[i]] = mine + each + (i == 0 ? rest : 0);
        }

        return result;
    }
}
