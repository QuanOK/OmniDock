using System.Text.RegularExpressions;

namespace NativeSpike.Core;

public enum NativePlatform { ZaloPc, TelegramDesktop, Dummy }

/// <summary>
/// Tên TK (S0-SPEC §1–2): chỉ <c>[a-z0-9-]</c>, ≤ 32 ký tự, dạng <c>&lt;nền tảng&gt;-&lt;n&gt;</c>.
/// Native: <c>zalopc-1/2</c>, <c>tgdesk-1/2</c>; <c>dummy-n</c> chỉ cho selftest.
/// </summary>
public sealed record AccountId
{
    private static readonly Regex Charset = new("^[a-z0-9-]{1,32}$", RegexOptions.CultureInvariant);
    private static readonly Regex Shape = new("^(zalopc|tgdesk|dummy)-([0-9]{1,2})$", RegexOptions.CultureInvariant);

    public string Value { get; }
    public NativePlatform Platform { get; }

    private AccountId(string v, NativePlatform p) { Value = v; Platform = p; }

    public static bool IsValidCharset(string? s) => s != null && Charset.IsMatch(s);

    public static bool TryParse(string? s, out AccountId? id)
    {
        id = null;
        if (!IsValidCharset(s)) return false;
        var m = Shape.Match(s!);
        if (!m.Success) return false;
        var p = m.Groups[1].Value switch
        {
            "zalopc" => NativePlatform.ZaloPc,
            "tgdesk" => NativePlatform.TelegramDesktop,
            _ => NativePlatform.Dummy,
        };
        id = new AccountId(s!, p);
        return true;
    }

    public static AccountId Parse(string s) =>
        TryParse(s, out var id) ? id! : throw new ArgumentException("Tên TK không hợp lệ", nameof(s));

    /// <summary>4 TK của NativeSpike (S0-SPEC §2).</summary>
    public static IReadOnlyList<AccountId> NativeAccounts { get; } =
        new[] { "zalopc-1", "zalopc-2", "tgdesk-1", "tgdesk-2" }.Select(Parse).ToArray();

    public override string ToString() => Value;
}
