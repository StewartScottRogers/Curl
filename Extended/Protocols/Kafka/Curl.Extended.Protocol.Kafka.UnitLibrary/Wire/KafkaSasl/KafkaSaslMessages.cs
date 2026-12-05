namespace Curl.Extended.Protocol.Kafka.Wire.KafkaSasl;

/// <summary>The error messages a refused SASL PLAIN authentication ends with (ADR-1082).</summary>
internal static class KafkaSaslMessages
{
    /// <summary>The broker does not enable PLAIN or any SCRAM mechanism; <paramref name="mechanisms"/> are the ones it does (none: the listener has no SASL).</summary>
    internal static string PlainNotEnabled(IReadOnlyList<string> mechanisms) =>
        mechanisms.Count == 0
            ? "SASL is not enabled on the Kafka listener, it offers no SASL mechanism"
            : $"Kafka broker does not enable SASL PLAIN, it enables: {string.Join(", ", mechanisms)}";

    /// <summary>The broker does not enable OAUTHBEARER, which <c>--oauth2-bearer</c> needs; <paramref name="mechanisms"/> are the ones it does (none: the listener has no SASL).</summary>
    internal static string OAuthBearerNotEnabled(IReadOnlyList<string> mechanisms) =>
        mechanisms.Count == 0
            ? "SASL is not enabled on the Kafka listener, it offers no SASL mechanism for --oauth2-bearer"
            : $"Kafka broker does not enable SASL OAUTHBEARER for --oauth2-bearer, it enables: {string.Join(", ", mechanisms)}";

    /// <summary>The broker refused the credentials with <paramref name="errorCode"/> and <paramref name="errorMessage"/>.</summary>
    internal static string AuthenticationFailed(short errorCode, string? errorMessage, string mechanism = KafkaSaslMechanisms.Plain) =>
        $"Kafka SASL {mechanism} authentication failed: {errorMessage ?? $"error {errorCode}"}";
}
