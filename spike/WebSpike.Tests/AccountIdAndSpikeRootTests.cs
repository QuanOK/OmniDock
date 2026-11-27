using System.IO;
using WebSpike.Core;

namespace WebSpike.Tests;

public class AccountIdAndSpikeRootTests
{
    [Theory]
    [InlineData("zalo-1", true)]
    [InlineData("messenger-2", true)]
    [InlineData("teams-1", true)]
    [InlineData("telegram-2", true)]
    [InlineData("whatsapp-1", true)]
    [InlineData("a", true)]
    [InlineData("12345678901234567890123456789012", true)] // đúng 32 ký tự
    [InlineData("123456789012345678901234567890123", false)] // 33 ký tự
    [InlineData("Zalo-1", false)]
    [InlineData("zalo_1", false)]
    [InlineData("../zalo", false)]
    [InlineData(@"..\zalo", false)]
    [InlineData("zalo 1", false)]
    [InlineData("záló-1", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void AccountId_ValidatesStrictly(string? id, bool expected)
    {
        Assert.Equal(expected, AccountId.IsValid(id));
        Assert.Equal(expected, AccountId.TryParse(id, out var parsed));
        if (expected)
            Assert.Equal(id, parsed.Value);
        else
            Assert.Throws<ArgumentException>(() => AccountId.RequireValid(id));
    }

    [Fact]
    public void SpikeRoot_ResolveRoot_RespectsOverrideAndEnvVar()
    {
        var envTemp = Path.Combine(Path.GetTempPath(), "od-spike-env-" + Guid.NewGuid().ToString("N"));
        var directTemp = Path.Combine(Path.GetTempPath(), "od-spike-arg-" + Guid.NewGuid().ToString("N"));

        Assert.Equal(Path.GetFullPath(envTemp), SpikeRoot.ResolveRoot(null, envTemp));
        Assert.Equal(Path.GetFullPath(directTemp), SpikeRoot.ResolveRoot(directTemp, envTemp));
    }

    [Fact]
    public void SpikeRoot_BuildsExpectedPathsUnderTempRoot()
    {
        var prev = Environment.GetEnvironmentVariable(SpikeRoot.EnvVarName);
        var tempRoot = Path.Combine(Path.GetTempPath(), "od-spike-root-" + Guid.NewGuid().ToString("N"));
        try
        {
            Environment.SetEnvironmentVariable(SpikeRoot.EnvVarName, tempRoot);
            var root = new SpikeRoot();

            Assert.Equal(Path.GetFullPath(tempRoot), root.Root);
            Assert.Equal(Path.Combine(root.Root, "web", "udf", "zalo-1"), root.WebUdfDir("zalo-1"));
            Assert.Equal(Path.Combine(root.Root, "web", "shared"), root.WebSharedDir);
            Assert.Equal(Path.Combine(root.Root, "downloads", "teams-2"), root.DownloadDir("teams-2"));
            Assert.Equal(Path.Combine(root.Root, "logs", "web-spike.log"), root.WebLogFile);
            Assert.Equal(Path.Combine(root.Root, "logs", "web-mem.csv"), root.WebMemCsvFile);

            Assert.Throws<ArgumentException>(() => root.WebUdfDir("../escape"));
            Assert.Throws<ArgumentException>(() => root.DownloadDir("Bad_Id"));
        }
        finally
        {
            Environment.SetEnvironmentVariable(SpikeRoot.EnvVarName, prev);
        }
    }

    [Fact]
    public void SpikeRoot_CreateUniqueSelftestRoot_AlwaysCreatesFreshSubfolderAndRefusesExisting()
    {
        var baseDir = Path.Combine(Path.GetTempPath(), "od-selftest-base-" + Guid.NewGuid().ToString("N"));
        try
        {
            var r1 = SpikeRoot.CreateUniqueSelftestRoot(baseDir);
            var r2 = SpikeRoot.CreateUniqueSelftestRoot(baseDir);

            Assert.NotEqual(r1.Root, r2.Root);
            Assert.True(SpikeRoot.IsUnder(r1.Root, baseDir));
            Assert.True(SpikeRoot.IsUnder(r2.Root, baseDir));
            Assert.StartsWith("selftest-", Path.GetFileName(r1.Root));
            Assert.StartsWith("selftest-", Path.GetFileName(r2.Root));

            // Từ chối nếu thư mục đích đã tồn tại (N7).
            var existingName = Path.GetFileName(r1.Root);
            Assert.Throws<IOException>(() => SpikeRoot.CreateUniqueSelftestRootAt(baseDir, existingName));

            // ValidateFreshRoot từ chối nếu đã có web-spike.log cũ.
            Directory.CreateDirectory(r1.LogsDir);
            File.WriteAllText(r1.WebLogFile, "old log");
            Assert.Throws<IOException>(() => SelftestRunner.ValidateFreshRoot(r1));
        }
        finally
        {
            if (Directory.Exists(baseDir)) Directory.Delete(baseDir, true);
        }
    }

    [Theory]
    [InlineData(new string[0], IsolationMode.Udf)]
    [InlineData(new[] { "--mode", "udf" }, IsolationMode.Udf)]
    [InlineData(new[] { "--mode", "profile" }, IsolationMode.Profile)]
    [InlineData(new[] { "--mode", "PROFILE" }, IsolationMode.Profile)]
    [InlineData(new[] { "--mode=profile" }, IsolationMode.Profile)]
    [InlineData(new[] { "--MODE=PROFILE" }, IsolationMode.Profile)]
    [InlineData(new[] { "--mode=udf" }, IsolationMode.Udf)]
    [InlineData(new[] { "--selftest", "--mode", "profile" }, IsolationMode.Profile)]
    [InlineData(new[] { "--mode" }, IsolationMode.Udf)]
    [InlineData(new[] { "--mode", "invalid" }, IsolationMode.Udf)]
    public void App_ParseMode_ParsesCliArgumentsCorrectly(string[] args, IsolationMode expected)
    {
        Assert.Equal(expected, App.ParseMode(args));
    }

    [Fact]
    public void App_HasFlag_MatchesCaseInsensitively()
    {
        Assert.True(App.HasFlag(new[] { "--SELFTEST", "--mode", "udf" }, "--selftest"));
        Assert.False(App.HasFlag(new[] { "--mode", "profile" }, "--selftest"));
    }
}
