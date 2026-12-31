using System.Security.Cryptography;
using Downs.SignIn.Models;
using Microsoft.Extensions.FileProviders;

namespace Downs.OperationsPortal.Api.SignIn;

/// <summary>What the Operations Portal supplies to the shared sign-in.</summary>
internal static class PortalSignIn
{
    // The build copies the page's own colors, fonts and logo here
    private const string LookFolder = "/look";

    internal static SignInSettings CreateSettings(
        IConfiguration configuration,
        Uri portalAddress
    ) =>
        new(
            PortalName: "Operations Portal",
            PortalOrigin: portalAddress,
            ClientId: "operations-portal",
            ApiAudience: "operations-api",
            SigningKey: ReadKey(configuration, "SignIn:SigningKey"),
            EncryptionKey: ReadKey(configuration, "SignIn:EncryptionKey"),
            StylesheetPaths: [$"{LookFolder}/theme.css", $"{LookFolder}/fonts.css"],
            LogoPath: $"{LookFolder}/downs-logo.svg"
        );

    /// <summary>Serves the sign-in page's files to people who haven't signed in yet.</summary>
    internal static void UseSignInFiles(this WebApplication app)
    {
        // The shared layout, from the sign-in library
        app.UseStaticFiles();
        app.UseStaticFiles(
            new StaticFileOptions
            {
                RequestPath = LookFolder,
                FileProvider = new PhysicalFileProvider(
                    Path.Join(AppContext.BaseDirectory, LookFolder)
                ),
            }
        );
    }

    private static RSA ReadKey(IConfiguration configuration, string settingName)
    {
        var key = RSA.Create();
        try
        {
            key.ImportPkcs8PrivateKey(
                Convert.FromBase64String(configuration[settingName] ?? ""),
                out _
            );
            return key;
        }
        catch (Exception exception) when (exception is FormatException or CryptographicException)
        {
            key.Dispose();
            // Without the original error, which could describe the key
            throw new InvalidOperationException(
                $"The {settingName} setting must be an RSA private key, as PKCS#8 in base64."
            );
        }
    }
}
