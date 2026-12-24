using Microsoft.Extensions.Options;

namespace DockCore.Agent.SignalR;

internal sealed class AgentHubOptionsValidator : IValidateOptions<AgentHubOptions>
{
    private static readonly string[] SupportedSchemes = [Uri.UriSchemeHttp, Uri.UriSchemeHttps];

    /// <inheritdoc />
    public ValidateOptionsResult Validate(string? name, AgentHubOptions options)
    {
        if (!IsSupportedHubUrl(url: options.Url))
            return ReportError(
                property: nameof(options.Url),
                reason: "must be an absolute HTTP or HTTPS URL"
            );

        if (options.RegistrationTimeout < TimeSpan.FromMilliseconds(milliseconds: 10) ||
            options.RegistrationTimeout > TimeSpan.FromDays(days: 1))
            return ReportError(
                property: nameof(options.RegistrationTimeout),
                reason: "must be between 10 milliseconds and one day"
            );

        if (options.RetryDelay < TimeSpan.FromMilliseconds(milliseconds: 1))
            return ReportError(
                property: nameof(options.RetryDelay),
                reason: "must be at least one millisecond"
            );

        if (options.MaxRetryDelay < options.RetryDelay)
            return ReportError(
                property: nameof(options.MaxRetryDelay),
                reason: $"must be at least {nameof(options.RetryDelay)}"
            );

        // Polly ограничивает обе задержки одними сутками.
        if (options.MaxRetryDelay > TimeSpan.FromDays(days: 1))
            return ReportError(property: nameof(options.MaxRetryDelay), reason: "cannot exceed one day");

        return ValidateOptionsResult.Success;
    }

    private static bool IsSupportedHubUrl(Uri? url)
    {
        if (url is not { IsAbsoluteUri: true })
            return false;

        return SupportedSchemes.Contains(value: url.Scheme, comparer: StringComparer.Ordinal);
    }

    private static ValidateOptionsResult ReportError(string property, string reason)
        => ValidateOptionsResult.Fail(failureMessage: $"{AgentHubOptions.SectionName}:{property} {reason}.");
}
