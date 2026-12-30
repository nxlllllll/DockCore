using DockCore.Shared;
using Microsoft.Extensions.Options;

namespace DockCore.Agent.SignalR;

internal sealed class AgentHubOptionsValidator : OptionsValidator<AgentHubOptions>
{
    private static readonly TimeSpan MinRegistrationTimeout = TimeSpan.FromMilliseconds(milliseconds: 10);
    private static readonly TimeSpan MaxDuration = TimeSpan.FromDays(days: 1);
    private static readonly TimeSpan MinRetryDelay = TimeSpan.FromMilliseconds(milliseconds: 1);

    /// <inheritdoc />
    protected override string SectionName => AgentHubOptions.SectionName;

    /// <inheritdoc />
    protected override ValidateOptionsResult Validate(AgentHubOptions options)
    {
        if (!IsSupportedHubUrl(url: options.Url))
            return ReportError(value: options.Url, reason: "must be an absolute HTTPS URL");

        if (!options.RegistrationTimeout.IsBetween(min: MinRegistrationTimeout, max: MaxDuration))
            return ReportError(value: options.RegistrationTimeout, reason: "must be between 10 milliseconds and one day");

        if (options.RetryDelay < MinRetryDelay)
            return ReportError(value: options.RetryDelay, reason: "must be at least one millisecond");

        if (options.MaxRetryDelay < options.RetryDelay)
            return ReportError(value: options.MaxRetryDelay, reason: $"must be at least {nameof(options.RetryDelay)}");

        // Polly ограничивает обе задержки одними сутками.
        if (options.MaxRetryDelay > MaxDuration)
            return ReportError(value: options.MaxRetryDelay, reason: "cannot exceed one day");

        if (options.MaxRejectionAttempts < 1)
            return ReportError(value: options.MaxRejectionAttempts, reason: "must be at least 1");

        return ValidateOptionsResult.Success;
    }

    private static bool IsSupportedHubUrl(Uri? url)
    {
        if (url is not { IsAbsoluteUri: true })
            return false;

        bool https = String.Equals(
            a: url.Scheme,
            b: Uri.UriSchemeHttps,
            comparisonType: StringComparison.Ordinal
        );
        return https && url.Host.Length > 0 && url.UserInfo.Length == 0;
    }
}
