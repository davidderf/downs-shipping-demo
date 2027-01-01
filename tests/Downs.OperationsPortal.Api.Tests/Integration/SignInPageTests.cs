using System.Net;
using System.Text.RegularExpressions;
using Xunit;

namespace Downs.OperationsPortal.Api.Tests.Integration;

public sealed partial class SignInPageTests
{
    [Fact]
    public async Task SignInPage_HasThePortalsNameAndAllItsFiles()
    {
        using var factory = PortalApi.Create();
        using var browser = PortalApi.OpenBrowser(factory);

        var page = await browser.BrowseAsync(browser.CreateAuthorizeAddress());

        Assert.Contains("Sign in to Operations Portal", page.Html);
        var files = FilePattern().Matches(page.Html).Select(match => match.Groups[1].Value);
        Assert.Contains(files, file => file.EndsWith("theme.css"));
        Assert.Contains(files, file => file.EndsWith("fonts.css"));
        Assert.Contains(files, file => file.EndsWith("downs-logo.svg"));
        foreach (var file in files)
        {
            await ReadFileAsync(file);
        }

        var fontsFile = files.Single(file => file.EndsWith("fonts.css"));
        var fonts = FontPattern()
            .Matches(await ReadFileAsync(fontsFile))
            .Select(match => match.Groups[1].Value)
            .ToList();
        Assert.Equal(4, fonts.Count);
        foreach (var font in fonts)
        {
            await ReadFileAsync(
                new Uri(new Uri($"http://localhost{fontsFile}"), font).AbsolutePath
            );
        }

        async Task<string> ReadFileAsync(string address)
        {
            using var response = await browser.OpenAsync(address);
            Assert.True(response.StatusCode == HttpStatusCode.OK, address);
            return await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        }
    }

    [GeneratedRegex("(?:href|src)=\"(/[^\"]+)\"")]
    private static partial Regex FilePattern();

    [GeneratedRegex(@"url\('([^']+)'\)")]
    private static partial Regex FontPattern();
}
