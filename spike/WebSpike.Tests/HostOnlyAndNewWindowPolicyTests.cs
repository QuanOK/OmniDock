using WebSpike.Core;

namespace WebSpike.Tests;

public class HostOnlyAndNewWindowPolicyTests
{
    [Theory]
    [InlineData("https://www.facebook.com/messages/t/123456789?foo=secret#frag", "www.facebook.com")]
    [InlineData("https://user:pass@chat.zalo.me:443/conversation?id=abc", "chat.zalo.me")]
    [InlineData("http://TEAMS.LIVE.COM/v2/?token=xyz", "teams.live.com")]
    [InlineData("about:blank", "about")]
    [InlineData("not a valid url", HostOnly.InvalidHost)]
    [InlineData("javascript:alert(1)", HostOnly.InvalidHost)]
    [InlineData("data:text/html,secret", HostOnly.InvalidHost)]
    [InlineData("", HostOnly.InvalidHost)]
    [InlineData(null, HostOnly.InvalidHost)]
    public void HostOnly_StripsPathQueryFragmentAndHandlesInvalidUrls(string? uri, string expected)
    {
        var host = HostOnly.Extract(uri);
        Assert.Equal(expected, host);
        Assert.DoesNotContain("secret", host, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("token", host, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("https://chat.zalo.me/", true, NewWindowAction.ChildWindow)]
    [InlineData("https://jr.zaloapp.com/qr", false, NewWindowAction.ChildWindow)]
    [InlineData("https://login.microsoftonline.com/common/oauth2", true, NewWindowAction.ChildWindow)]
    [InlineData("https://teams.live.com/v2/", true, NewWindowAction.ChildWindow)]
    [InlineData("https://www.facebook.com/login/", true, NewWindowAction.ChildWindow)]
    [InlineData("https://scontent.fbcdn.net/v/file", true, NewWindowAction.ChildWindow)]
    [InlineData("https://web.telegram.org/k/", true, NewWindowAction.ChildWindow)]
    [InlineData("https://web.whatsapp.com/", true, NewWindowAction.ChildWindow)]
    [InlineData("about:blank", true, NewWindowAction.DeferredPopup)]
    [InlineData("about:blank", false, NewWindowAction.Block)]
    [InlineData("", true, NewWindowAction.DeferredPopup)]
    [InlineData("", false, NewWindowAction.Block)]
    [InlineData("https://example.com/article", true, NewWindowAction.ExternalBrowser)]
    [InlineData("https://evilzalo.me/phish", true, NewWindowAction.ExternalBrowser)]
    [InlineData("https://facebook.com.evil.org/phish", true, NewWindowAction.ExternalBrowser)]
    [InlineData("https://example.com/ad-popup", false, NewWindowAction.Block)]
    [InlineData("file:///C:/Windows/win.ini", true, NewWindowAction.Block)]
    [InlineData("javascript:void(0)", true, NewWindowAction.Block)]
    public void NewWindowPolicy_ClassifiesPlatformExternalDeferredAndBlockedUrls(
        string uri, bool userInitiated, NewWindowAction expected)
    {
        Assert.Equal(expected, NewWindowPolicy.Classify(uri, userInitiated));
    }

    [Fact]
    public void NewWindowPolicy_SupportsExtraInternalDomainsAndEnterpriseSso()
    {
        var act = NewWindowPolicy.Classify("https://selftest.local/popup.html", false, new[] { "selftest.local" });
        Assert.Equal(NewWindowAction.ChildWindow, act);

        var okta = NewWindowPolicy.Classify("https://company.okta.com/oauth2/authorize", true, new[] { "okta.com" });
        Assert.Equal(NewWindowAction.ChildWindow, okta);
    }

    [Theory]
    [InlineData("about:blank", ChildNavigationAction.Allow)]
    [InlineData("https://login.microsoftonline.com/oauth2", ChildNavigationAction.Allow)]
    [InlineData("https://sso.corp.okta.com/login", ChildNavigationAction.Allow)]
    [InlineData("https://bat-ky.example/phish", ChildNavigationAction.CancelAndOpenExternal)]
    [InlineData("file:///C:/Windows/win.ini", ChildNavigationAction.Cancel)]
    [InlineData("javascript:alert(1)", ChildNavigationAction.Cancel)]
    [InlineData("", ChildNavigationAction.Cancel)]
    public void NewWindowPolicy_ClassifyChildNavigation_EnforcesAllowedHosts(string uri, ChildNavigationAction expected)
    {
        var act = NewWindowPolicy.ClassifyChildNavigation(uri, new[] { "okta.com" });
        Assert.Equal(expected, act);
    }
}
