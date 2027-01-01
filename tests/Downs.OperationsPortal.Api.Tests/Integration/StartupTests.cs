using Microsoft.AspNetCore.Hosting;
using Xunit;

namespace Downs.OperationsPortal.Api.Tests.Integration;

public sealed class StartupTests
{
    [Theory]
    [InlineData("SignIn:SigningKey", "")]
    [InlineData("SignIn:SigningKey", "bm90LWEta2V5")]
    [InlineData("SignIn:EncryptionKey", "")]
    [InlineData("SignIn:EncryptionKey", "not base64")]
    [InlineData("ConnectionStrings:Downs", "")]
    public void Startup_WithoutAUsableSetting_NamesItAndNotItsValue(string name, string value)
    {
        using var factory = PortalApi
            .Create()
            .WithWebHostBuilder(host => host.UseSetting(name, value));

        var exception = Assert.Throws<InvalidOperationException>(() => factory.CreateClient());

        Assert.Contains(name, exception.Message);
        if (value.Length > 0)
        {
            Assert.DoesNotContain(value, exception.ToString());
        }
    }

    [Theory]
    [InlineData("KeyVault:Address", "not-an-address")]
    [InlineData("KeyVault:Address", "http://vault.example.com")]
    [InlineData("KeyVault:IdentityClientId", "")]
    public void Startup_WithoutAUsableKeyVaultSetting_NamesIt(string name, string value)
    {
        using var factory = PortalApi
            .Create()
            .WithWebHostBuilder(host =>
                host.UseSetting("KeyVault:Address", "https://vault.example.com")
                    .UseSetting("KeyVault:IdentityClientId", Guid.Empty.ToString())
                    .UseSetting(name, value)
            );

        var exception = Assert.Throws<InvalidOperationException>(() => factory.CreateClient());

        Assert.Contains(name, exception.Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("*")]
    [InlineData("https://*")]
    [InlineData("localhost:5173")]
    public void Startup_WithoutWebAddressAsPortalOrigin_Fails(string portalOrigin)
    {
        using var factory = PortalApi.Create(portalOrigin: portalOrigin);

        var exception = Assert.Throws<InvalidOperationException>(() => factory.CreateClient());

        Assert.Contains("PortalOrigin", exception.Message);
    }
}
