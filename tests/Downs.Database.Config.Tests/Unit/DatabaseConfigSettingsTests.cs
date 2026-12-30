using Xunit;

namespace Downs.Database.Config.Tests.Unit;

public sealed class DatabaseConfigSettingsTests
{
    private readonly Dictionary<string, string?> _variables = new()
    {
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
                "server.example.com",
                "example-database",
                "example-api-id",
                new Guid("11111111-2222-3333-4444-555555555555")
            ),
            settings
        );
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
