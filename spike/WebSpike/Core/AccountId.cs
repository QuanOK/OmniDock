using System.Text.RegularExpressions;

namespace WebSpike.Core;

/// <summary>
/// Mã tài khoản đã kiểm hợp lệ theo S0-SPEC §1: chỉ [a-z0-9-], độ dài 1..32.
/// Không thể tạo thực thể hợp lệ chứa ký tự bất kỳ / chuỗi nhạy cảm từ người dùng.
/// </summary>
public readonly record struct AccountId
{
    public const int MaxLength = 32;
    public const string Pattern = "^[a-z0-9-]{1,32}$";
    private static readonly Regex ValidRegex = new(Pattern, RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private readonly string? _value;

    private AccountId(string value) => _value = value;

    public string Value => _value ?? throw new InvalidOperationException("AccountId chưa được khởi tạo hợp lệ.");

    public static bool IsValid(string? id) => !string.IsNullOrEmpty(id) && ValidRegex.IsMatch(id);

    public static string RequireValid(string? id, string paramName = "accountId")
    {
        if (!IsValid(id))
            throw new ArgumentException($"Mã tài khoản không hợp lệ (chỉ [a-z0-9-], tối đa {MaxLength} ký tự).", paramName);
        return id!;
    }

    public static AccountId Parse(string? id, string paramName = "accountId") =>
        new(RequireValid(id, paramName));

    public static bool TryParse(string? id, out AccountId result)
    {
        if (IsValid(id))
        {
            result = new AccountId(id!);
            return true;
        }
        result = default;
        return false;
    }

    public override string ToString() => _value ?? string.Empty;
}
