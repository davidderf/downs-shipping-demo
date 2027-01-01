using System.Security.Cryptography;

namespace Downs.SignIn.Models;

/// <summary>What a portal supplies to use the shared sign-in.</summary>
/// <param name="PortalName">Shown on the sign-in page.</param>
/// <param name="PortalOrigin">The address of the portal's page.</param>
/// <param name="ClientId">The portal's page, as registered in the database.</param>
/// <param name="ApiAudience">
/// The portal's API. It accepts only access tokens made for this name, so a token from one portal
/// never works in another.
/// </param>
/// <param name="StylesheetPaths">The portal's own colors and fonts.</param>
public sealed record SignInSettings(
    string PortalName,
    Uri PortalOrigin,
    string ClientId,
    string ApiAudience,
    RSA SigningKey,
    RSA EncryptionKey,
    IReadOnlyList<string> StylesheetPaths,
    string LogoPath
);
