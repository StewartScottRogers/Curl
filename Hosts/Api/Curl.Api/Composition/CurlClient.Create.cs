using Curl.Api.EngineContracts;
using Curl.Engine;
using Curl.Extension.Composition;
using Curl.Protocol.Abstractions;

namespace Curl.Api;

/// <summary>The engine-building half of <see cref="CurlClient"/> (BL-2497).</summary>
public sealed partial class CurlClient
{
    /// <summary>
    /// A client over a new <see cref="ManagedCurlEngine"/>, the managed engine, with the default
    /// <see cref="CurlClientOptions"/>. The client owns the engine and disposes it with itself.
    /// </summary>
    /// <returns>The new client.</returns>
    public static CurlClient Create() => Create(new CurlClientOptions());

    /// <summary>
    /// A client over a new <see cref="ManagedCurlEngine"/>, the managed engine, with
    /// <paramref name="options"/>. The client owns the engine and disposes it with itself. Its
    /// transfers reach Curl's extensions as the <c>curl</c> tool's do, unless the
    /// <c>CURL_EXTENSIONS</c> environment variable is <c>0</c> (ADR-0999, ADR-1071): the extensions' handlers, and
    /// the transfer, connection, resolver and certificate check hooks a request's <see cref="CurlRequest.ExtensionOptions"/>
    /// switch on (ADR-1625).
    /// </summary>
    /// <param name="options">The defaults applied to every easy handle the client creates.</param>
    /// <returns>The new client.</returns>
    public static CurlClient Create(CurlClientOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return Create(
            options,
            Environment.GetEnvironmentVariable,
            ExtendedProtocolHandlers.Create,
            ExtensionHookActivation.Registered,
            ClientDiagnosticLog.Open(options.LogLevel, options.LogFile, TimeProvider.System, static () => System.Console.Error));
    }

    /// <summary>
    /// A client over a new <see cref="ManagedCurlEngine"/> whose transfers reach the handlers
    /// <paramref name="extensionHandlers"/> builds and the hooks <paramref name="hooks"/> activates, unless
    /// <paramref name="readEnvironmentVariable"/> turns the extensions off (<see cref="ExtendedProtocolHandlers.For"/>).
    /// </summary>
    /// <param name="options">The defaults applied to every easy handle the client creates.</param>
    /// <param name="readEnvironmentVariable">Reads <c>CURL_EXTENSIONS</c>.</param>
    /// <param name="extensionHandlers">Builds the extensions' handlers.</param>
    /// <param name="hooks">
    /// Activates the extensions' hooks for a transfer's extension options; the client uses its
    /// <see cref="ExtensionHookActivation.ForOneClient"/>, so one <c>--ratelimit-pace</c> hook paces all its requests (ADR-1629).
    /// </param>
    /// <param name="diagnosticLog">The client's diagnostic log (ADR-1631), which the client closes with itself; <see langword="null"/> for none.</param>
    /// <returns>The new client.</returns>
    internal static CurlClient Create(
        CurlClientOptions options,
        Func<string, string?> readEnvironmentVariable,
        Func<ProtocolHandlerServices, IEnumerable<IProtocolHandler>> extensionHandlers,
        ExtensionHookActivation hooks,
        ClientDiagnosticLog? diagnosticLog = null) =>
        ExtendedProtocolHandlers.For(readEnvironmentVariable) is null
            ? new(new ManagedCurlEngine(null, null, diagnosticLog?.Log), options, ownsEngine: true) { DiagnosticLog = diagnosticLog }
            : CreateWithExtensions(options, readEnvironmentVariable, extensionHandlers, hooks.ForOneClient(), diagnosticLog);

    private static CurlClient CreateWithExtensions(
        CurlClientOptions options,
        Func<string, string?> readEnvironmentVariable,
        Func<ProtocolHandlerServices, IEnumerable<IProtocolHandler>> extensionHandlers,
        ExtensionHookActivation clientHooks,
        ClientDiagnosticLog? diagnosticLog) =>
        new(new ManagedCurlEngine(extensionHandlers, clientHooks.HooksFor, diagnosticLog?.Log), options, ownsEngine: true)
        {
            AcceptsExtensionOptions = true,
            ExtensionOptionReader = RequestExtensionOptionReader.For(readEnvironmentVariable),
            ExtensionHooks = clientHooks,
            DiagnosticLog = diagnosticLog,
        };

    /// <summary>The engine every transfer runs on.</summary>
    internal ICurlEngine Engine => _engine;
}
