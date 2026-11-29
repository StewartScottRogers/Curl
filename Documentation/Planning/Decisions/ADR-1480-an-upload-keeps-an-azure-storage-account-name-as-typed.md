# ADR-1480: An upload keeps an Azure Storage account name as typed

- Status: Accepted
- Date: 2026-11-28
- Decided by Claude under Stewart's delegation (BL-6118; fitness finding EXT-130)

## Context

ADR-1445 writes the host of an `s3` or `gs` `-T` URL as typed and left `az` alone, because
the Azure Storage mapping reads some numeric hosts as an IP address. It reads others as an
account name: a numeric spelling whose first octet is 0 (`12345678`, `0x10`). `-T` rewrote
those to a dotted quad, so `abfss://fs@12345678/x` sent the upload and the bearer token to
`0.188.97.78`, and `az://12345678/ctr/b` was read in the emulator layout and failed.

## Decision

`UploadTransferUrl` writes the host of an `az://`, `abfs://` or `abfss://` URL as typed, so
an upload maps the account as a download does. The exception is a host `CurlUrl` reads as an
IPv4 address with a first octet other than 0 (`0x7f000001`, `127.1`): that is an emulator's
address, so it is written as the dotted quad, as before, and the upload connects to it.
This replaces the last of ADR-1445's alternatives ("`az://` is left alone").

## Alternatives

- Write every Azure host as typed: `-T f abfss://fs@0x7f000001/x` would fail to resolve a
  host it reaches today.
- Call the Azure Storage mapping's rule from `Curl.Cli`: hosts may reference an extension,
  the command-line library may not.
