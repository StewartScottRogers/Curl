# ADR-2004: A download verifier judges the whole file, and `--dane` asks its resolver through the proxy

- Status: Accepted
- Date: 2026-12-27
- Decision: Decided by Claude under Stewart's delegation (BL-7463, BL-7470, BL-7478, BL-7482, BL-7511, BL-7485)
- Amends: [ADR-1101](ADR-1101-sigstore-bundle-verifies-a-download-before-it-is-written.md) (a resumed download), [ADR-1156](ADR-1156-dane-extension-checks-tlsa-records-validated-from-the-root-with-dane.md) and [ADR-1828](ADR-1828-a-certificate-checks-own-lookups-go-through-the-tunnel-or-are-refused.md) (how `--dane` reaches its resolver), [ADR-1164](ADR-1164-webdav-tools-list-and-sync-a-collection-through-curls-http-stack.md) (the exit status of an incomplete sync)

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
  `206` is the part received (RFC 9530), and does not claim more.
- A plain `>> file` in the shell still appends a verified body to whatever is there; Curl cannot see it.

## Added for BL-7478 and BL-7482: what a storage upload stores, and what `--content-digest` judges

The same review found that an `s3`, `gs`, `az` or `abfs` upload of a file that shrank stored what was left with exit 0, that an S3
multipart completion answered with anything but an `Error` counted as success, and that `--content-digest` failed correct transfers.

- **An upload is as long as its source was when the transfer started** (`StartLengthUpload`). A source that ends sooner fails with exit
  26 and the message curl gives for `-T` over HTTP. Bytes added later are not sent, as curl sends none past its `Content-Length`.
  `-T -` has no length and is read to its end; so is a source of length zero, which Linux gives for the files of `/proc`.
- **Nothing is made final.** A source that shrinks within the first part, block or, for `gs`, at all is found before any request. Later, S3
  gets AbortMultipartUpload, also when an upload of unknown length passes 10,000 parts, and Azure gets no block list. A Data Lake upload
  begins by creating the file, which replaces an old one: that waits for the first block, and if the source shrinks after it
  the file created is deleted, on the condition that it still has the ETag it was created with. An old file of that name is lost then.
- **Only a `CompleteMultipartUploadResult` completes an S3 upload**; an `Error` stays exit 22, and any other body is exit 8. The upload is not aborted
  then, since the object may exist.
- **`--content-digest` does not judge content curl left out of the output**: a redirect `-L` follows, a 416 to a `-C` download that is
  complete, and a whole answer exactly as long as the `-C` offset, which curl does not read. Every other response is judged, the last one of a chain included.
- `Repr-Digest` covers the whole representation, so a `206` that is a part cannot be judged by it; one whose `Content-Range` is
  all of it now is.

## Added for BL-7511 and BL-7485: every extended protocol's upload, and an incomplete `--webdav-sync`

The extended protocols besides `s3`, `gs`, `az`, `abfs` and `smb` sent a file that shrank as if what was left were all of it, with exit 0 from a server that accepted it. `--webdav-sync` exited 0 after refusing members.

- **The composition holds every extended protocol's `-T` file to its length at the start** (`StartLengthUploadProtocolHandler` and
  `StartLengthUploadStream`), so a new extension has the check without doing anything. The read past the shortened end throws, and the transfer is
  exit 26 with curl's message whatever the handler made of it. `s3`, `gs`, `az`/`abfs` and `smb` check it themselves and are left alone. `-T -`
  and a file of length zero are read to their end.
- **Nothing is padded or completed.** The message protocols read the whole upload before announcing its length, so they send none of it.
  `plugin` passes bytes on as it reads them: the helper is ended with its input still open, never told the upload is over. `syslog` sends each line
  as a message; those already sent are whole and stay sent.
- **`abfs` still replaces a file by creating it at its own path.** Writing to a temporary path and renaming would keep the old file when the
  source shrinks after the first 8 MiB, but a SAS for that one file does not allow a second path, and the renamed file has the temporary file's owner
  and access list, not those of the file it replaces: silent changes to uploads that work, against a loss that now is exit 26.
- **`--webdav-sync` copies what it can, then fails with exit 23** when it refused a member, as for a case collision. The message names the first
  ten refused, standard output all of them. Any other failure comes first.
