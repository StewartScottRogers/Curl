# ADR-1545: `--proto` and `--proto-redir` name the schemes the extensions serve, with extensions on

- Status: Accepted
- Date: 2026-12-05
- Decided by Claude under Stewart's delegation (EXT-145, BL-6411).

## Context

`--proto` and `--proto-redir` read a value from curl's own scheme list, so `curl --proto =smb smb://host/share/x`, `--proto -smb`
and `--proto =s3 s3://b/k` all failed with `curl: unrecognized protocol` and exit 2. Only deny-all (`--proto =https`) could stop an
extended protocol, and no extended protocol could be allowed alone. With `CURL_EXTENSIONS=0` exit 2 is right: curl 8.23.0 knows no
such scheme (ADR-1528).

## Decision

- The host hands the command-line parser the schemes the extensions serve (`ExtensionListing.Schemes`, empty with
  `CURL_EXTENSIONS=0`) as `CommandLineParser.Parse`'s `extensionSchemes`. The CLI library learns them as a plain list and
  references no extension.
- `CommandLineProtocolSet.Read` starts from curl's schemes plus those, so `--proto -ftp` keeps the extended schemes allowed and
  `all` includes them, and a name in either list is accepted in any case and read lowercase. Any other name is refused as before.
- The tool applies the list through `CURLOPT_PROTOCOLS_STR`, whose check (`protocol2num`) is libcurl's. The same schemes reach it as
  `EasyNetworkOptions.HostProtocolNames`, which the Libcurl setter accepts as names beside libcurl's own and which is empty by default,
  so libcurl-as-library behaves as before.
- With `CURL_EXTENSIONS=0` nothing changes: no extension scheme is known, so `--proto =smb` stays exit 2 `unrecognized protocol 'smb'`.
- `--proto-default` is unchanged; `--help` keeps curl's text. `--ai-help extensions` states that the options may name an extension's
  scheme.

## Consequences

`--proto =smb` allows only SMB and `--proto -smb` makes an `smb://` URL fail with exit 1 `Protocol "smb" is disabled`; redirects
follow `--proto-redir` the same way.