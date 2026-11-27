using System.Text.RegularExpressions;

namespace WebSpike.Core;

/// <summary>Kiểm hợp lệ mã tài khoản theo S0-SPEC §1: chỉ [a-z0-9-], độ dài 1..32.</summary>
public static class AccountId
{
    public const int MaxLength = 32;
    public const string Pattern = "^[a-z0-9-]{1,32}$";
    private static readonly Regex ValidRegex = new(Pattern, RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static bool IsValid(string? id) => !string.IsNullOrEmpty(id) && ValidRegex.IsMatch(id);

    public static string RequireValid(string? id, string paramName = "accountId")
    {
        if (!IsValid(id))
            throw new ArgumentException($"Mã tài khoản không hợp lệ (chỉ [a-z0-9-], tối đa {MaxLength} ký tự).", paramName);
        return id!;
    }
}
