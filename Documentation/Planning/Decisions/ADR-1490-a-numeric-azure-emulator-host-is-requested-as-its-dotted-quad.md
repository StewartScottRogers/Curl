# ADR-1490: A numeric Azure Storage emulator host is requested as its dotted quad (BL-6130)

Status: Accepted. Decided by Claude under Stewart's delegation.

## Context
ADR-1346 reads `0x7f000001`, `127.1` and `2130706433` as emulator addresses, but the URL mapping passed them to the
connection as typed, so a download failed with `curl: (6) Could not resolve host: 0x7f000001`. An upload already
connected, because it writes the dotted quad (ADR-1489).

## Decision
`AzureStorageUrlMapping` writes every numeric spelling of a routable IPv4 address as its dotted quad, in the endpoint
host and so in the `Host` header and certificate check, as curl normalises a numeric host. This replaces ADR-1291's
"the host is used as it is" for these spellings only.

## Consequences
Downloads and uploads of one URL connect to the same address. `--resolve` and `--connect-to` entries for such a host
match the dotted quad, as they do in curl.
