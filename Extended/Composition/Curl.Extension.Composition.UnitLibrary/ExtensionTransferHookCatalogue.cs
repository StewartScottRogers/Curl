using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Transfer;

namespace Curl.Extension.Composition;

/// <summary>
/// Every extension's transfer hook activator, one entry per line (ADR-1007): each gives the extension's
/// <see cref="ITransferHook" /> when an option group gave its option, otherwise <see langword="null" />. Each
/// extension task adds its own line and nothing else here; the file is marked <c>merge=union</c> in
/// <c>.gitattributes</c> and listed in <c>Tasks/SharedListFiles.txt</c>, so lanes adding different extensions
/// do not overlap. A host passes them to <see cref="TransferHooks.ActivatedBy" /> for each option group. Plain
/// method references, no reflection, so native AOT sees every type. A hook that sends several requests, or changes a
/// request's method or URL, is listed before the <c>--dpop</c> hook, so each request is signed on its own (ADR-1439).
/// The <c>--checksum</c> and <c>--sigstore-bundle</c> hooks are listed before every hook that sends its own requests or puts a file
/// together, so they judge the file that is written (ADR-2004).
/// </summary>
public static class ExtensionTransferHookCatalogue
{
    /// <summary>Gets the activators, in the order their hooks see the request.</summary>
    public static IReadOnlyList<Func<ExtensionOptionValues, ITransferHook?>> Entries { get; } =
    [
        BodyReplacingHookExclusivity.HookFor,
        WebSocketReplExclusivity.HookFor,
        GraphQl.GraphQlTransferHook.ActivatedBy,
        Curl.Extension.JsonRpc.JsonRpcExtension.HookFor,
        ConnectRpc.ConnectRpcExtension.HookFor,
        Curl.Extension.WebSocketSubprotocols.WebSocketSubprotocolsExtension.HookFor,
        Curl.Extended.Protocol.Coap.Observe.CoapObserveTransferHook.ActivatedBy,
        Curl.Extension.ServerSentEvents.ServerSentEventsExtension.HookFor,
        Curl.Extension.Checksum.ChecksumExtension.HookFor,
        Curl.Extension.Sigstore.SigstoreExtension.HookFor,
        Curl.Extension.SegmentedDownload.SegmentedDownloadExtension.HookFor,
        OAuth2.Options.OAuth2Options.ActivatedBy,
        Curl.Extension.ResumableUpload.ResumableUploadExtension.HookFor,
        Curl.Extension.WebDavTools.WebDavToolsExtension.HookFor,
        Curl.Extension.DeltaDownload.DeltaDownloadExtension.HookFor,
        PrivacyPass.Options.PrivacyPassOptions.ActivatedBy,
        Curl.Extension.Checksum.ChecksumExtension.HookFor,
        Curl.Extension.Sigstore.SigstoreExtension.HookFor,
        Curl.Extension.WebSocketRepl.WebSocketReplExtension.HookFor,
        Curl.Extension.ContentDigest.ContentDigestExtension.HookFor,
        Curl.Extension.StructuredFields.StructuredFieldsExtension.HookFor,
        Curl.Extension.Har.HarExtension.HookFor,
        Curl.Extension.ClientHints.ClientHintsExtension.HookFor,
        Curl.Extension.OpenTelemetry.OpenTelemetryExtension.HookFor,
        Curl.Extension.CodeGeneration.CodeGenerationExtension.HookFor,
        Curl.Extension.RateLimit.RateLimitExtension.HookFor,
        Curl.Extension.WebSocketExtendedConnect.Option.WebSocketExtendedConnectExtension.HookFor,
        Curl.Extension.GrpcWeb.GrpcWebExtension.HookFor,
        Curl.Extension.RecordReplay.RecordReplayExtension.HookFor,
        // --segments is inside every hook that reads the response, so each sees the joined download as one, and outside
        // the hooks that answer for one request, so each segment is authorised on its own (ADR-2002, ADR-1439).
        Curl.Extension.SegmentedDownload.SegmentedDownloadExtension.HookFor,
        PrivacyPass.Options.PrivacyPassOptions.ActivatedBy,
        Curl.Extension.Dpop.DpopExtension.HookFor,
        Curl.Extended.Protocol.DnsQuery.Client.DnsQueryExtension.HookFor,
        Curl.Extension.OsCredentialStore.OsCredentialStoreExtension.HookFor,
        Curl.Extended.Protocol.Grpc.Client.GrpcExtension.HookFor,
        Curl.Extension.CompressionDictionary.CompressionDictionaryExtension.HookFor,
        Curl.Extension.ObliviousHttp.ObliviousHttpExtension.HookFor,
        Curl.Extended.Protocol.Syslog.Client.SyslogExtension.HookFor,
        // --cache-dir stays last: it stands in for curl's handler, so every hook above sees a cache hit as it sees a download (ADR-2002).
        // Add a new hook above it.
        Curl.Extension.HttpCache.HttpCacheExtension.HookFor,
    ];
}
