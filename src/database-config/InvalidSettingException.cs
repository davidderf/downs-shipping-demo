namespace Downs.Database.Config;

/// <summary>Names the environment variable, never its value.</summary>
internal sealed class InvalidSettingException(string variableName)
    : Exception("An environment variable is missing or invalid")
{
    public string VariableName { get; } = variableName;
}
