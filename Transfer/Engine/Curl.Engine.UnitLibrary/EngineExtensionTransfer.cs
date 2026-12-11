using Curl.Api.Options;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// The transfer a host's extensions are asked to hook (ADR-1625): its options, whose
/// <see cref="EasyOptions.ExtensionOptions" /> say which extensions it switches on, and what the engine lends the hooks
/// to make requests of their own (ADR-1039).
/// </summary>
/// <param name="Options">The transfer's options.</param>
/// <param name="Connector">The transfer's pooling connector, the one curl's own handlers connect through.</param>
/// <param name="Listener">The transfer's loopback listener.</param>
public sealed record EngineExtensionTransfer(EasyOptions Options, IConnector Connector, IConnectionListener Listener);
