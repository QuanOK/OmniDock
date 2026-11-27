namespace NativeSpike.Core;

/// <summary>
/// Tham số dòng lệnh Telegram Desktop (S0-SPEC §6): LUÔN <c>-workdir &lt;root&gt;\native\telegram\&lt;acc&gt;</c> + <c>-noupdate</c>.
/// Thiếu -workdir thì Telegram có thể dùng <c>%APPDATA%\Telegram Desktop</c> (dữ liệu thật) → hàm ném lỗi thay vì trả về.
/// </summary>
public static class TelegramArgs
{
    public static IReadOnlyList<string> Build(string? workdir, string spikeRoot)
    {
        if (string.IsNullOrWhiteSpace(workdir)) throw new ArgumentException("Thiếu -workdir", nameof(workdir));
        if (!SpikeRoot.IsUnder(workdir, spikeRoot)) throw new ArgumentException("-workdir nằm ngoài gốc spike", nameof(workdir));
        var full = Path.GetFullPath(workdir);
        // Telegram tự nối "tdata" dưới workdir; workdir phải là thư mục TK, không phải gốc/engines.
        if (SpikeRoot.IsUnder(full, Path.Combine(spikeRoot, "engines")))
            throw new ArgumentException("-workdir không được nằm trong engines", nameof(workdir));
        return new[] { "-workdir", full, "-noupdate" };
    }

    /// <summary>Kiểm lại danh sách tham số cuối cùng ngay trước khi chạy (an toàn kép).</summary>
    public static bool IsSafe(IReadOnlyList<string> args, string spikeRoot)
    {
        int i = -1;
        for (int k = 0; k < args.Count; k++)
            if (string.Equals(args[k], "-workdir", StringComparison.OrdinalIgnoreCase)) { if (i >= 0) return false; i = k; }
        return i >= 0 && i + 1 < args.Count && SpikeRoot.IsUnder(args[i + 1], spikeRoot)
            && !SpikeRoot.IsUnder(args[i + 1], Path.Combine(spikeRoot, "engines"))
            && args.Contains("-noupdate", StringComparer.OrdinalIgnoreCase);
    }
}
