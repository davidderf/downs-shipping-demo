using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace Downs.OperationsPortal.Api.Accounts;

/// <summary>Accepts requests that have the accounts key in their X-Api-Key header.</summary>
internal sealed class AccountsKeyAuthentication(
    IConfiguration configuration,
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory loggers,
    UrlEncoder encoder
) : AuthenticationHandler<AuthenticationSchemeOptions>(options, loggers, encoder)
{
    public const string SchemeName = "AccountsKey";
    private const string KeySetting = "Accounts:ApiKey";
    private const string KeyHeader = "X-Api-Key";

    // ASP.NET Core logs these reasons, so they never include a key
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var expectedKey = configuration[KeySetting];
        if (string.IsNullOrWhiteSpace(expectedKey))
        {
            return Task.FromResult(AuthenticateResult.Fail($"{KeySetting} is not set up"));
        }

        if (!IsCorrectKey(expectedKey, Request.Headers[KeyHeader]))
        {
            return Task.FromResult(
                AuthenticateResult.Fail($"The {KeyHeader} header is missing or wrong")
            );
        }

        var caller = new ClaimsPrincipal(new ClaimsIdentity(SchemeName));
        return Task.FromResult(
            AuthenticateResult.Success(new AuthenticationTicket(caller, SchemeName))
        );
    }

    /// <summary>
    /// Always takes the same time for the same length of header, so timing can't reveal the key.
    /// False when no key is set up.
    /// </summary>
    internal static bool IsCorrectKey(string? expectedKey, string? receivedKey) =>
        !string.IsNullOrWhiteSpace(expectedKey)
        && CryptographicOperations.FixedTimeEquals(
            SHA256.HashData(Encoding.UTF8.GetBytes(expectedKey)),
            SHA256.HashData(Encoding.UTF8.GetBytes(receivedKey ?? ""))
        );
}
