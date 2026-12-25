using Curl.Tls;

namespace Curl.Quic;

/// <summary>Shared set-up for the <see cref="QuicClientConnectionState" /> tests.</summary>
internal static class QuicClientConnectionStateTest
{
    /// <summary>The settings of curl's build for <c>localhost</c>, whose ClientHello fills two datagrams.</summary>
    public static QuicClientSettings CurlSettings { get; } = new() { Tls = QuicClientSettings.CreateLibreSslTlsSettings("localhost") };

    /// <summary><see cref="CurlSettings" /> with X25519MLKEM768 left out, so that the ClientHello fits in one datagram.</summary>
    public static QuicClientSettings CurlSettingsWithoutMlKem { get; } = CurlSettings with
    {
        Tls = CurlSettings.Tls with
        {
            SupportedGroups = [TlsNamedGroup.X25519, TlsNamedGroup.Secp256r1, TlsNamedGroup.Secp384r1, TlsNamedGroup.Secp521r1],
            KeyShareGroups = [TlsNamedGroup.X25519],
        },
    };

    /// <summary>A client with <see cref="CurlSettingsWithoutMlKem" /> unless given others, fixed randomness, a verifier that accepts every chain and a clock that moves only when <paramref name="clock" /> is advanced.</summary>
    public static QuicClientConnectionState Client(QuicClientSettings? settings = null, QuicTestVerifier? verifier = null, ManualTimerTimeProvider? clock = null) =>
        new(settings ?? CurlSettingsWithoutMlKem, new QuicTestRandomSource(), verifier ?? new QuicTestVerifier(), clock ?? new ManualTimerTimeProvider());
}
