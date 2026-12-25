# Curl.Extension.Dpop.UnitLibrary

The DPoP extension (ADR-0999, ADR-1145), tested against RFC 9449. Namespace `Curl.Extension.Dpop`. It references
only `Curl.Extension.Abstractions.UnitLibrary` and the shared layers it brings.

- `DpopExtension` gives the `--dpop <key file>` option, its description and its hook activator, which
  `Curl.Extension.Composition` registers.
- `DpopTransferHook` sends a fresh DPoP proof with every HTTP request, sends `--oauth2-bearer` as
  `Authorization: DPoP`, keeps each origin's last `DPoP-Nonce` and retries once a 400 or 401 that demands a new one with `use_dpop_nonce`,
  with its `-T` upload and streamed request body rewound (no retry when either cannot be). It runs inside every hook
  that sends several requests or changes a request's method or URL, so each request gets its own proof (ADR-1426,
  ADR-1439); a scheme carried by HTTP (`grpc`, `mcp`, `signalr`, `socketio`, `ws`, `mqtt5+ws`, `webtransport`) has a proof naming the method and URI of the handler's first HTTP request (ADR-1832). It puts a `RequestHeadersSigner`
  on the transfer, with which a handler making further requests (gRPC server reflection, MCP, SignalR) gives each its own proof (ADR-1454, ADR-1888). Nonces are kept per HTTP origin.
  `DpopAttempt` holds one try's response until the hook keeps it. Its hook is an `IDpopKeySource`: it lends the key
  (`DpopPostProofKey`) to the OAuth2 extension's hook, which runs before it, proves its token requests with that key and
  adds `Authorization: DPoP <token>` for this hook to sign with its `ath` (ADR-1367).
- `DpopProof` builds the proof JWT from a `DpopRequest`; `DpopKey` (`EcDpopKey`, `RsaDpopKey`) signs it and gives
  the public JWK; `DpopKeyFile` reads the PEM key file.

Tested against the specification, not against curl. Held to the four quality gates in the root
`CLAUDE.md`. Its tests are in `Curl.Extension.Dpop.UnitTests`.
