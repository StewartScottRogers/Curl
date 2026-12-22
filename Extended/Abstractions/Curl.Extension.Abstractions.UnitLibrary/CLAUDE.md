# Curl.Extension.Abstractions.UnitLibrary

The contract for extensions that need more than a URL scheme (ADR-0999). Namespace
`Curl.Extension.Abstractions`. Every extension may reference it; it references only `Curl.Protocol.Abstractions`, whose types its transfer, connection and resolver hooks use.

- `ExtensionOption` is one long command-line option an extension adds: its name without `--`, its
  `ExtensionOptionArgument` (`None` for a flag, `Value` for one value) and its one-line help. An
  extension declares it in one file and adds one line for it to `Curl.Extension.Composition`'s
  `ExtensionOptionCatalogue` (ADR-1006).
- `ExtensionOptionValues` is what one option group gave those options, which the extension reads at
  transfer time: `IsGiven` and `ValueOf` (the empty string for a flag, the last value given wins).
  Its `TlsTrust` (`ExtensionTlsTrust`: `-k`, `--cacert`, `--capath`, `--ssl-no-revoke`) is what an extension opening a TLS
  connection of its own verifies the server with (ADR-1353).
- `Transfer/ITransferHook` is what an activated extension does to one transfer: request headers added
  after curl's, a stream the response body passes through before curl's output, and the finished
  `TransferResult` (status, headers, timings). `TransferHooks.ActivatedBy` keeps the hooks whose option
  was given; a host passes `TransferHooks.Around` to the engine (ADR-1007), which gives each handler
  back unchanged when no hook is active. Its `ExecuteAsync(context, next)` runs the transfer, the hooks
  outermost first in request order and curl's handler innermost (ADR-1019): a hook may skip `next` and
  write its own response and `TransferResult` (a fresh cached response), or call `next` with
  `context.WithOutputs(...)` (`TransferContextOutputs`) to capture curl's response and write a different
  one (a stored response for a 304), or with `context.WithRequest(url, method, body)`
  (`TransferContextRequests`) to send a request of its own (a WebDAV `PROPFIND`) through curl's HTTP stack; a
  null method or body keeps the transfer's own; `RoutedThrough(proxy)` replaces its proxy (ADR-1702). By default it calls `next` unchanged. A hook adds `-w`
  variables by returning a `TransferResult` whose `Report` carries `ExtensionWriteOutValues` (name to
  text, `result with { Report = result.Report with { ExtensionWriteOutValues = ... } }`): `%{name}` prints
  the value only for a name curl has no variable of, so a curl variable is never shadowed, and a name
  given no value stays unknown (ADR-1130).
- `Transfer/IDpopKeySource` is a transfer hook that holds a DPoP key (RFC 9449) and `Transfer/IDpopKey` that key as
  other hooks get it: its JWK thumbprint and a proof for a `POST`. The hooking handler lends the first source among the
  hooks to the others as `TransferHookServices.DpopKeySource`, so a token one of them fetches is bound to the key
  (ADR-1367).
- `TransferHookServices.StandardInput` is the transfer's standard input, the stream `-d @-` reads: the process's in the console,
  the curl tool's stdin in curl-mcp, empty in Curl.Api. A hook that reads typed input reads it and never Console (ADR-1633).
- `TransferHookServices.StandardError` is where a hook writes what it tells the user, the run's standard error: the process's in the
  console, the curl tool's `standardError` in curl-mcp, `TextWriter.Null` in Curl.Api. A hook writes there and never to Console (ADR-1635).
- `Transfer/RequestHeadersSigner` signs a request a handler makes besides the transfer's own, such as a gRPC server
  reflection request (ADR-1454). A hook puts one on the transfer with `context.WithRequestSigner(signer)` and the handler
  asks `context.SignedHeadersFor(method, url, headers)` (`TransferContextRequestSigning`), which finds it through every
  context that implements `IWrappingTransferContext`; a hook listed after `--dpop`'s that wraps a context implements it.
- `Connection/IConnectionHook` supplies the connector (and optionally the datagram connector) a
  transfer runs over in place of curl's, given curl's so it can reach a first hop through it.
  `ConnectionHooks.ActivatedBy` keeps the one hook whose option was given and throws an
  `ArgumentException` naming every option when two or more were; a host passes `ConnectorOver` and
  `DatagramConnectorOver` to the engine (ADR-1010), which keep curl's connectors when no hook is active.
- `Resolution/IResolverHook` supplies the `IDnsResolver` a transfer looks host names up with in place
  of curl's (DNS-over-TLS, DNS-over-QUIC, Oblivious DoH), given curl's. `ResolverHooks.ActivatedBy`
  keeps the one hook whose option was given and throws an `ArgumentException` naming every option when
  two or more were, or one was beside `--doh-url`; a host passes `ResolverOver` to the engine's
  `extensionResolver` (ADR-1012), which keeps curl's resolver when no hook is active. `CheckedBy` and `Through`
  lend the hook `ResolverHookServices`: the certificate checks and the proxy selector (ADR-1701).
- `Certificates/ICertificateCheckHook` adds a check to a server's certificate chain after curl's own
  verification accepted it (DANE/TLSA, Certificate Transparency, ML-DSA): it returns `null` to let the
  chain stand or the message the transfer fails with as exit 60. `CertificateCheckHooks.ActivatedBy` keeps
  every hook whose option was given, run in order until one refuses; a host passes `ConnectorOver` and
  `TlsProviderOver` to the engine's `extensionCertificateConnector` and `extensionTlsProvider` (ADR-1016).
  A chain curl refused, a reused connection the checks accepted and a connection without TLS pass through, so a
  check can only add a refusal; a connect with TLS, QUIC included, is always checked, on an empty chain if it reported none (ADR-1682).
  A kept connection's in-place TLS is judged by its session's `TlsUpgrade`; a refused one is replaced (ADR-1715).
  An extension that runs its own handshake asks `HandshakeCertificateChecks`: `VerifyChainBeforeChecks` in it, then
  `RefusalOfChecksAsync` before sending anything; `VerifyServerCertificateChain` refuses under a check (ADR-1695). A check is given the host and the port the connection was made to: the connect's
  target port, or for an in-place upgrade (STARTTLS) the port the checking connector opened the plaintext connection
  to, or `null` when it did not open it (ADR-1141).
- `Arguments/IArgumentExpander` turns one extension option's value into curl command-line arguments (URLs, `-X`,
  `-H`, `--data-binary`, `--next`), so an extension can supply whole requests. `ArgumentExpansion.Expand` replaces
  each expander's `--name value` or `--name=value` in the top-level arguments with them (not after a bare `--`, not in
  `-K` files, and not again in an expansion); a host calls it before parsing (ADR-1040). The expander reads files and
  the environment through `ArgumentExpansionContext`'s delegates, and throws `ArgumentExpansionException` to end the
  run with `curl: <message>` and its `CurlExitCode` before any transfer.
- `Arguments/ITrailingArgumentExpander` is an `IArgumentExpander` that also takes what follows its option in the same
  `--next` group (ADR-1051): the values of its `CompanionOptions` and the positional arguments its
  `ClaimsPositionalArgument` accepts, such as `--openapi s --operation getPet petId=5`. `ArgumentExpansion.Expand`
  holds its option until the group ends, removes those arguments, and hands them to
  `ArgumentsFor(ClaimedArguments, ...)` beside the value, each list in command-line order (`CompanionOptionValue`s
  and strings). A positional argument it does not claim stays a URL, and one right after an option that may take it
  as its value (`-d a=1`) is never claimed.

- `UrlPercentDecoding` decodes a part of an extension protocol's URL (ADR-1429): `BytesOf` gives every `%XX` its
  byte, for a field that carries bytes; `Utf8TextOf` gives the text, or `null` when those bytes are not valid UTF-8,
  for a field that can only hold text, which the extension then refuses.

- `Transfer/SslRequiredRefusal`: a cleartext scheme's handler asks it first, so `--ssl-reqd` ends with exit 64, nothing sent (ADR-1704).

Held to the four quality gates in the root `CLAUDE.md`. Its tests are in
`Curl.Extension.Abstractions.UnitTests`.
