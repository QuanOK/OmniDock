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
        if (!expected)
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
}
