// Nguồn: MultiDepLao src/MultiDepLao.Core/Authenticode.cs (GPL-3.0) — thêm hằng người ký Telegram.
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;

namespace NativeSpike.Core;

/// <summary>Kiểm chữ ký Authenticode (WinVerifyTrust) + đọc chủ thể chứng chỉ người ký.</summary>
public static class Authenticode
{
    /// <summary>Zalo thật: "CN=VNG GROUP JSC, O=VNG GROUP JSC, ...". So khớp trường O=.</summary>
    public const string ZaloSignerOrg = "VNG";
    /// <summary>Telegram Desktop: người ký "Telegram FZ-LLC".</summary>
    public const string TelegramSigner = "Telegram FZ-LLC";

    public static string? OrganizationOf(string? subject) => Field(subject, "O=");
    public static string? CommonNameOf(string? subject) => Field(subject, "CN=");

    private static string? Field(string? subject, string key)
    {
        if (string.IsNullOrWhiteSpace(subject)) return null;
        foreach (var part in subject.Split(','))
        {
            var p = part.Trim();
            if (p.StartsWith(key, StringComparison.OrdinalIgnoreCase)) return p.Substring(key.Length).Trim().Trim('"');
        }
        return null;
    }

    public static bool SubjectOrgContains(string? subject, string token) =>
        OrganizationOf(subject) is { } o && o.Contains(token, StringComparison.OrdinalIgnoreCase);

    /// <summary>Người ký (O= hoặc CN=) chứa "Telegram FZ-LLC".</summary>
    public static bool IsTelegramSubject(string? subject) =>
        SubjectOrgContains(subject, TelegramSigner) ||
        (CommonNameOf(subject) is { } cn && cn.Contains(TelegramSigner, StringComparison.OrdinalIgnoreCase));

    public static bool VerifyZalo(string exe) => VerifySigned(exe, s => SubjectOrgContains(s, ZaloSignerOrg));
    public static bool VerifyTelegram(string exe) => VerifySigned(exe, IsTelegramSubject);

    /// <summary>Chữ ký hợp lệ (WinVerifyTrust) và chủ thể thỏa <paramref name="subjectOk"/>.</summary>
    public static bool VerifySigned(string file, Func<string?, bool> subjectOk)
    {
        try
        {
            if (!WinVerifyTrustOk(file)) return false;
            return subjectOk(SignerSubject(file));
        }
        catch { return false; }
    }

    private static string SignerSubject(string file)
    {
#pragma warning disable SYSLIB0057
        using var cert = new X509Certificate2(X509Certificate.CreateFromSignedFile(file));
#pragma warning restore SYSLIB0057
        return cert.Subject;
    }

    private static readonly Guid GenericVerifyV2 = new("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");

    private static bool WinVerifyTrustOk(string file)
    {
        var fi = new WINTRUST_FILE_INFO { cbStruct = (uint)Marshal.SizeOf<WINTRUST_FILE_INFO>(), pcwszFilePath = file };
        var pFile = Marshal.AllocHGlobal(Marshal.SizeOf<WINTRUST_FILE_INFO>());
        try
        {
            Marshal.StructureToPtr(fi, pFile, false);
            var data = new WINTRUST_DATA
            {
                cbStruct = (uint)Marshal.SizeOf<WINTRUST_DATA>(),
                dwUIChoice = 2,            // WTD_UI_NONE
                fdwRevocationChecks = 0,   // WTD_REVOKE_NONE
                dwUnionChoice = 1,         // WTD_CHOICE_FILE
                pFile = pFile,
                dwStateAction = 0,
                dwProvFlags = 0x00000010,  // WTD_CACHE_ONLY_URL_RETRIEVAL
            };
            var action = GenericVerifyV2;
            return WinVerifyTrust(IntPtr.Zero, ref action, ref data) == 0;
        }
        finally { Marshal.FreeHGlobal(pFile); }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WINTRUST_FILE_INFO
    {
        public uint cbStruct;
        [MarshalAs(UnmanagedType.LPWStr)] public string pcwszFilePath;
        public IntPtr hFile;
        public IntPtr pgKnownSubject;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WINTRUST_DATA
    {
        public uint cbStruct;
        public IntPtr pPolicyCallbackData;
        public IntPtr pSIPClientData;
        public uint dwUIChoice;
        public uint fdwRevocationChecks;
        public uint dwUnionChoice;
        public IntPtr pFile;
        public uint dwStateAction;
        public IntPtr hWVTStateData;
        public IntPtr pwszURLReference;
        public uint dwProvFlags;
        public uint dwUIContext;
        public IntPtr pSignatureSettings;
    }

    [DllImport("wintrust.dll", ExactSpelling = true, SetLastError = false)]
    private static extern int WinVerifyTrust(IntPtr hwnd, ref Guid action, ref WINTRUST_DATA data);
}
