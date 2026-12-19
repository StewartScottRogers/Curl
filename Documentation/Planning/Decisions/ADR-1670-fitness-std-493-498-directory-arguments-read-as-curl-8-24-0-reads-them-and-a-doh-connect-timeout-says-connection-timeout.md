# ADR-1670: Fitness STD-493 and STD-498: directory arguments read as curl 8.24.0 reads them, and a DoH connect timeout says `Connection timeout`

- Status: Accepted
- Date: 2026-12-19
- Task: BL-6909
- Decided by Claude under Stewart's delegation.

## Context

The outside fitness review of 2026-12-18 found two small differences from curl 8.24.0. Both were re-measured on
2026-12-19 with `curlimages/curl:8.24.0` on Linux (the DoH server an `openssl s_server -www` container on a Docker network).

- STD-493: curl's Linux and macOS builds open a directory, and only reading it fails. `-K dir`, `-H @dir`,
  `--proxy-header @dir` and a `config = "dir"` line read it as an empty file, so the transfer goes on. `--variable v@dir`
  is refused with exit 26 and only `curl: option --variable: error encountered when reading a file` and the try-help
  line, with no `Failed to open` line. `-d`, `--data-urlencode` and `-w` already behaved so (CGR-069); Windows keeps
  its `Failed to open` and `cannot read config from` lines.
- STD-498: a DoH server that accepts and never answers ends with `--connect-timeout` as
  `curl: (28) Connection timeout after N ms`, and under `-v` that line is followed by
  `Failed to connect to <host>:<port> after N ms: Timeout was reached`. With `-m` it is still
  `Resolving timed out after N milliseconds` and nothing follows.

## Decision

- `IDataFileReader.OpensAsUnreadableDirectory` (false on Windows, `Directory.Exists` elsewhere) now also answers the
  config reader (`ConfigFileApplier.ApplyFile`: an empty file), the header reader (`ReadAtFile` with its
  read-unreadable-as-empty flag, renamed `readsUnreadableInputAsEmpty`: no header added) and `--variable` (the two-line refusal).
- `TcpConnector` ends a resolve its connect limit cancelled, when its resolver is a `DohDnsResolver` and the limit is
  `--connect-timeout`, not `-m` (`IsConnectLimitMaxTime`), with `Connection timeout after N ms` and the closing
  `Failed to connect ...` line, as for a connect. Any other resolver, and `-m`, keep `Resolving timed out`.

## Consequences

The Linux branch is reached on every host through the platform flag the parser and reader already take, so each
platform's answer is pinned by its own test (`Std493DirectoryArgumentTests`, `Std498DohConnectTimeoutTests`).
