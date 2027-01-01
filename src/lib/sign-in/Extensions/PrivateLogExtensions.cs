using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Downs.SignIn.Extensions;

/// <summary>
/// Hides framework logs that can hold tokens, addresses with codes, and what someone entered.
/// </summary>
internal static class PrivateLogExtensions
{
    private static readonly (string CategoryPrefix, LogLevel MinLevel)[] Limits =
    [
        ("Microsoft.AspNetCore", LogLevel.Warning),
        ("OpenIddict", LogLevel.Warning),
        // Warns on every sign-in page that it replaced our cache header, although both say no-store
        ("Microsoft.AspNetCore.Antiforgery", LogLevel.Error),
        // These log exceptions that our own code also logs, without their messages
        ("OpenIddict.Server.OpenIddictServerDispatcher", LogLevel.None),
        ("OpenIddict.Validation.OpenIddictValidationDispatcher", LogLevel.None),
    ];

    /// <summary>
    /// Adds the limits to every rule, because only the most specific rule counts. As a rule of its
    /// own, a limit would lose to a setting for a longer category or for one log destination.
    /// </summary>
    internal static void HidePrivateLogs(this IServiceCollection services) =>
        services.PostConfigure<LoggerFilterOptions>(options =>
        {
            LoggerFilterRule[] rules =
            [
                // For logs that no other rule is about
                new(null, null, options.MinLevel, null),
                .. options.Rules,
            ];
            options.Rules.Clear();
            foreach (var rule in rules)
            {
                options.Rules.Add(AddLimits(rule));
            }
        });

    private static LoggerFilterRule AddLimits(LoggerFilterRule rule) =>
        new(rule.ProviderName, rule.CategoryName, rule.LogLevel, (provider, category, level) =>
            IsAllowed(category, level) && rule.Filter?.Invoke(provider, category, level) != false
        );

    private static bool IsAllowed(string? category, LogLevel level) =>
        Limits.All(limit =>
            level >= limit.MinLevel
            || category?.StartsWith(limit.CategoryPrefix, StringComparison.OrdinalIgnoreCase)
                != true
        );
}
