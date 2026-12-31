using System.Security.Cryptography;
using Downs.Testing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

[assembly: AssemblyFixture(typeof(SqlServerFixture))]

namespace Downs.OperationsPortal.Api.Tests.Integration;

/// <summary>Starts the API with every setting that it needs.</summary>
internal static class PortalApi
{
    private const string NoDatabase = "Server=not-used.example.com;Database=Downs";

    public static readonly string AccountsKey = Convert.ToBase64String(
        RandomNumberGenerator.GetBytes(32)
    );

    private static readonly string SigningKey = CreateKey();
    private static readonly string EncryptionKey = CreateKey();

    public static WebApplicationFactory<Program> Create(
        string? connectionString = null,
        string portalOrigin = "http://localhost:5173"
    ) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(host =>
            host.UseSetting("PortalOrigin", portalOrigin)
                .UseSetting("ConnectionStrings:Downs", connectionString ?? NoDatabase)
                .UseSetting("SignIn:SigningKey", SigningKey)
                .UseSetting("SignIn:EncryptionKey", EncryptionKey)
                .UseSetting("Accounts:ApiKey", AccountsKey)
        );

    public static SignInFlow OpenBrowser(WebApplicationFactory<Program> factory) =>
        new(factory.Server.CreateHandler(), "http://localhost");

    private static string CreateKey()
    {
        using var key = RSA.Create(2048);
        return Convert.ToBase64String(key.ExportPkcs8PrivateKey());
    }
}
