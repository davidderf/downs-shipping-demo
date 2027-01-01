using Xunit;

namespace Downs.Database.Config.Tests.Unit;

public sealed class DatabaseConfigSettingsTests
{
    private readonly Dictionary<string, string?> _variables = new()
    {
        ["PORTAL_ORIGIN"] = "https://portal.example.com",
        ["DATABASE_SERVER"] = "server.example.com",
        ["DATABASE_NAME"] = "example-database",
        ["API_IDENTITY_NAME"] = "example-api-id",
        ["API_IDENTITY_CLIENT_ID"] = "11111111-2222-3333-4444-555555555555",
    };

    [Fact]
    public void Read_AllVariablesSet_ReturnsThem()
    {
        var settings = DatabaseConfigSettings.Read(_variables.GetValueOrDefault);

        Assert.Equal(
            new DatabaseConfigSettings(
                new Uri("https://portal.example.com"),
                LocalConnectionString: null,
                new AzureDatabaseSettings(
                    "server.example.com",
                    "example-database",
                    "example-api-id",
                    new Guid("11111111-2222-3333-4444-555555555555")
                )
            ),
            settings
        );
    }

    [Fact]
    public void Read_LocalConnectionString_NeedsNoAzureVariables()
    {
        var settings = DatabaseConfigSettings.Read(
            new Dictionary<string, string?>
            {
                ["PORTAL_ORIGIN"] = "http://localhost:5173",
                ["LOCAL_CONNECTION_STRING"] = "Server=example",
            }.GetValueOrDefault
        );

        Assert.Equal(new(new Uri("http://localhost:5173"), "Server=example", null), settings);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("*")]
    [InlineData("portal.example.com")]
    [InlineData("ftp://portal.example.com")]
    public void Read_NoWebAddressAsPortalOrigin_NamesTheVariable(string? value)
    {
        _variables["PORTAL_ORIGIN"] = value;
        _variables["LOCAL_CONNECTION_STRING"] = "Server=example";

        var error = Assert.Throws<InvalidSettingException>(() =>
            DatabaseConfigSettings.Read(_variables.GetValueOrDefault)
        );

        Assert.Equal("PORTAL_ORIGIN", error.VariableName);
    }

    [Theory]
    [InlineData("DATABASE_SERVER", null)]
    [InlineData("DATABASE_SERVER", "")]
    [InlineData("DATABASE_NAME", null)]
    [InlineData("DATABASE_NAME", " ")]
    [InlineData("API_IDENTITY_NAME", null)]
    [InlineData("API_IDENTITY_NAME", "")]
    [InlineData("API_IDENTITY_CLIENT_ID", null)]
    [InlineData("API_IDENTITY_CLIENT_ID", "")]
    public void Read_VariableMissing_NamesTheVariable(string variable, string? value)
    {
        _variables[variable] = value;

        var error = Assert.Throws<InvalidSettingException>(() =>
            DatabaseConfigSettings.Read(_variables.GetValueOrDefault)
        );

        Assert.Equal(variable, error.VariableName);
    }

    [Fact]
    public void Read_ClientIdIsNotAGuid_NamesTheVariableButNotItsValue()
    {
        _variables["API_IDENTITY_CLIENT_ID"] = "pat@example.com";

        var error = Assert.Throws<InvalidSettingException>(() =>
            DatabaseConfigSettings.Read(_variables.GetValueOrDefault)
        );

        Assert.Equal("API_IDENTITY_CLIENT_ID", error.VariableName);
        Assert.DoesNotContain("pat@example.com", error.ToString());
    }
}
