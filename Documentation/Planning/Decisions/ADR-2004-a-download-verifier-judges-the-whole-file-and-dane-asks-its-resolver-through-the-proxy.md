# ADR-2004: A download verifier judges the whole file, and `--dane` asks its resolver through the proxy

- Status: Accepted
- Date: 2026-12-27
- Decision: Decided by Claude under Stewart's delegation (BL-7463, BL-7470)
- Amends: [ADR-1101](ADR-1101-sigstore-bundle-verifies-a-download-before-it-is-written.md) (a resumed download), [ADR-1156](ADR-1156-dane-extension-checks-tlsa-records-validated-from-the-root-with-dane.md) and [ADR-1828](ADR-1828-a-certificate-checks-own-lookups-go-through-the-tunnel-or-are-refused.md) (how `--dane` reaches its resolver)

## Context

The outside fitness review of 2026-12-27 found two extensions that gave less than they promise.

- `--sigstore-bundle` with `-C` judged only the bytes received. A server that answered the range with the whole signed file
  had it accepted and appended to whatever was on disk: exit 0, and a file that does not match the bundle.
- `--dane` asked its resolver by UDP from the client although `-x` was given, so the resolver saw the client's address and the
  name of the server. The tunnel options were covered (ADR-1828); a proxy was not.

Looking for other ways round the first one showed a second: `--segments` ran outside `--sigstore-bundle` and `--checksum`, so each
segment was judged alone. A server that answered every range with the whole signed file, and claimed a multiple of its length, had
each segment pass and the joined file differ.

## Decision

- **`--sigstore-bundle` refuses a resumed download with exit 2** before anything is sent, as `--checksum` does (ADR-1344). Reading
  the prefix from disk to verify the whole was the alternative; a transfer hook sees an output stream and not the file, and the
  prefix could change between the check and the append. `-C -` with no file, or an empty one, starts at offset 0 and is verified.
  The existing file is left as it was.
- **`--checksum` and `--sigstore-bundle` run outside `--segments`, `--zsync` and every other hook that sends its own requests**
  (`ExtensionTransferHookCatalogue`), so they judge what is written. `--checksum` with `--segments`, which failed on every honest
  server, now works.
- **`--dane` asks its resolver through the proxy selected for it.** `https://<resolver>:<port>/` stands for the resolver, as in
  ADR-1716, so `-x`, the SOCKS options, `--preproxy`, `https_proxy`, `ALL_PROXY`, `--noproxy` and `NO_PROXY` choose as they do for such
  a URL. When that gives no proxy, the variable of each of the option group's URL schemes is tried (`ftps_proxy`, `imaps_proxy`), because
  the transfer the lookup is about goes through that one.
- **The lookups go over TCP** (RFC 7766): CONNECT through an HTTP or HTTPS proxy, the SOCKS handshake through a SOCKS one. No UDP
  channel is opened, though SOCKS5 has one: TCP works with every kind, and DNSSEC answers are often truncated over UDP anyway.
- **It fails closed.** A proxy that cannot be used, does not answer or refuses the resolver's port ends the transfer with exit 60, and
  the message names the proxy. Nothing is asked directly instead.
- **A tunnel comes first.** Under `--ssh-jump`, `--wireguard` or `--masque` the resolver is asked through the tunnel (ADR-1828), also
  when a proxy variable is set; `--ssh-jump` and `--wireguard` refuse a transfer that would use a proxy themselves.
- An HTTPS proxy is verified with the `--proxy-*` trust options and `--proxy-cert`.

## Consequences

- A proxy that allows CONNECT to port 443 only now fails a `--dane` transfer that worked before by going round it. `--noproxy <resolver>`
  asks the resolver directly, and `--dane <resolver>:443` helps where the resolver listens there.
- The proxy's own name, and the resolver's name for a proxy that takes only addresses (`socks4://`, `socks5://`), are looked up with
  the system's resolver, as the resolver's name is without a proxy. Neither names the server.
- As in ADR-1716 a proxy credential is sent as `Basic` only.
- `--mldsa-verify` and `--require-sct` make no lookup and judge no body. `--content-digest` judges each response's own content, which for a
  `206` is the part received (RFC 9530), and does not claim more. Neither changes.
- A plain `>> file` in the shell still appends a verified body to whatever is there; Curl cannot see it.
