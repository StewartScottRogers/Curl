# Curl.Extension.Composition.UnitLibrary

The one place that lists Curl's extensions: what Curl adds beyond upstream curl (ADR-0999).
Namespace `Curl.Extension.Composition`.

- `ExtensionSwitch.Variable` is `CURL_EXTENSIONS`, which turns every extension off when `0`: the
  extensions' options, expanders, listings and handlers. A host that parses a command line then also
  has the parser refuse the options only Curl has (ADR-1402).
- `ExtendedProtocolHandlers.For(readEnvironmentVariable)` gives the factory a host passes to
  `EngineComposition.CreateProtocolHandlers`' `extensionHandlers`, or `null` when `CURL_EXTENSIONS`
  is `0`. `Curl.Console`'s `CurlComposition` passes it in both production compositions. The factory
  builds every extension over the services with `ReadEnvironmentVariable` set to that reader, so an
  in-process run's environment reaches the extensions (ADR-1192).
- `ControlCharacterEscapingProtocolHandler` goes around every extended protocol's handler and writes each control character
  of a failure message as `\xHH` (ADR-1861). Option extensions escape server text in their messages themselves.
- `StartLengthUploadProtocolHandler`, inside it, holds the `-T` upload of every extended protocol to its length at the start: a file that
  shrinks ends the transfer with exit 26 (ADR-2004). `s3`, `gs`, `az`/`abfs` and `smb` check it themselves (`IUploadLengthCheckingProtocolHandler`).
- `ExtensionCatalogue.Entries` holds one handler factory per extension, one line each. An extension
  task adds its own line and nothing else here; the file is `merge=union` and a shared list file.
- `ExtensionOptionCatalogue.Entries` holds each extension's long command-line option (`ExtensionOption`),
  one line each, also `merge=union` and a shared list file. `ExtensionCommandLineOptions.For(readEnvironmentVariable,
  isCurlLongOption)` gives them (none when `CURL_EXTENSIONS` is `0`) and fails, naming both, when one has the
  name of a curl option or of another extension option (ADR-1006).
- `ExtensionDescriptionCatalogue.Entries` holds each extension's `ExtensionDescription`, one line each, also `merge=union`
  and a shared list file. `ExtensionListing` builds `curl --extended-help`' lines and `curl --ai-help extensions`' Markdown
  from them, or says extensions are off when `CURL_EXTENSIONS` is `0` (ADR-1008); `ExtensionListing.Schemes` gives their
  schemes, none under `CURL_EXTENSIONS=0`, for the MCP host's URL and `version` tools (ADR-1181).
- `ExtensionTransferHookCatalogue.Entries` holds each extension's transfer hook activator (its `ITransferHook`
  when its option was given, else `null`), one line each, in an order that matters, so it is not `merge=union`.
  `Curl.Console`'s `CurlComposition.ExtensionTransferHooksOf` passes them to `TransferHooks.ActivatedBy` for each
  option group and hands the engine `TransferHooks.Around`, or `null` when the group activated none (ADR-1007).
- `ExtensionConnectionHookCatalogue.Entries` holds each extension's connection hook activator (its `IConnectionHook`
  when its option was given, else `null`), one line each, also `merge=union` and a shared list file.
  `CurlComposition.ExtensionConnectionHooksOf` passes them to `ConnectionHooks.ActivatedBy` for each option group
  and hands the engine its `ConnectorOver` and `DatagramConnectorOver`, or `null` for both without a hook; two
  hooks are curl's command-line error with exit 2 (ADR-1010, ADR-1014).
- `ExtensionResolverHookCatalogue.Entries` holds each extension's resolver hook activator (its `IResolverHook`
  when its option was given, else `null`), one line each, also `merge=union` and a shared list file.
  `CurlComposition.ExtensionResolverHooksOf` passes them to `ResolverHooks.ActivatedBy` with whether the group gave
  `--doh-url`, and hands `ResolverOver` to the engine twice: as `CreateTransports`' `wrapLookUps`, so the TCP and UDP
  connectors look names up through it, and as `CreateProtocolHandlers`' `extensionResolver`. Two resolver claimants
  (two hooks, or a hook and `--doh-url`) are curl's command-line error with exit 2 (ADR-1012).
- `ExtensionCertificateCheckHookCatalogue.Entries` holds each extension's certificate check hook activator (its
  `ICertificateCheckHook` when its option was given, else `null`), one line each, also `merge=union` and a shared list
  file. `CurlComposition.ExtensionCertificateCheckHooksOf` passes them to `CertificateCheckHooks.ActivatedBy` for each
  option group and hands the engine its `ConnectorOver` and `TlsProviderOver` as `extensionCertificateConnector` and
  `extensionTlsProvider`, or `null` for both without a hook; every activated check runs, and the first refusal fails
  the transfer with exit 60. The connector lent to the transfer and scheme hooks is checked too (ADR-1682). FTPS data connections are not checked yet (ADR-1016).
- `ExtensionArgumentExpanderCatalogue.Entries` holds each extension's `IArgumentExpander`, one line each, also
  `merge=union` and a shared list file. `CurlCommandRunner.RunAsync` hands them to `ArgumentExpansion.Expand`, which
  replaces each expander's option and value with the expander's curl arguments before the command line is parsed,
  none under `CURL_EXTENSIONS=0`; an expander's option is also listed in `ExtensionOptionCatalogue` (ADR-1040).

Rules (enforced by `VerifyExtensionIsolation` in `Directory.Build.props`):

- Only the hosts and the extensions reference this project; the engine and every `Curl.Protocol.*`
  never do.
- This is the only project that references the `Curl.Extension.<Name>` libraries.

Held to the four quality gates in the root `CLAUDE.md`. Its tests are in
`Curl.Extension.Composition.UnitTests`.
