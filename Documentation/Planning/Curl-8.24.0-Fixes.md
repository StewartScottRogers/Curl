# curl 8.24.0 bug fixes: what Curl has, what is filed

ADR-1641 step 3, made by BL-6748 on 2026-12-16. The source is the `RELEASE-NOTES` of the
curl 8.24.0 tarball, which lists 448 bug fixes; the number in brackets after a fix is upstream's
issue or pull request number. A fix is one of:

- **Curl** - already in Curl, with the file or the probe that shows it. Probes ran this repository's
  `curl.exe` (Debug build of `work/dark-factory` at `f5128df063`) against loopback servers and
  `file://`, and, where the behaviour did not change in 8.24.0, against curl 8.22.0 for comparison.
- **case test<n>** - an upstream case in the vendored data (BL-6747) reaches it, so the gap run
  (BL-6749) measures it. "passes" means the case passes now. "fails now" means it fails now, was not
  on the ratchet at 8.23.0 or is new in 8.24.0, and the gap run files it. A case the harness skips
  (`<postcheck>` perl line, a libtest or unit program with no port) does not count as reaching a
  fix: that fix is probed or filed here instead.
- **BL-####** - the task filed for it. Each quotes the upstream fix and names the exit code or bytes.

The 29 cases that left the ratchet at BL-6747 are each in one filed task: 31 and 3612 in BL-6761,
392 and 382 in BL-6762, 423 in BL-6763, 428, 786, 790 and 2194 in BL-6764, 430 and 459 in BL-6765,
1015 and 1624 in BL-6766, 722 in BL-6767, 1020 and 1558 in BL-6768, 1490 in BL-6769, 1404 in
BL-6770, 1449 in BL-6771, 1520 in BL-6772, 1654 in BL-6773, 1671 in BL-6774, 1683 in BL-6775, 3038
in BL-6776, 2824 in BL-6777, 3221 in BL-6778, 1185, 1488, 1554, 1627 and 551 in BL-6780, 1210 in
BL-6786. The cases 5033, 5036 and 5037 of BL-6743 are in BL-6779. The FTP and FTPS QUIT change
(`ftp: stop sending QUIT [197]`) is BL-6760.

## Prefixes skipped

| Prefix or kind | Why |
| --- | --- |
| `cmake`, `autotools`, `build`, `configure`, `CMake/`, `Makefile`, `INSTALL*`, `DISTROS*`, `DEPENDENCIES`, `Dockerfile`, `GIT-INFO`, `VERSIONS`, `msvc`, `windows`, `amiga`, `macos`, `socketpair`, `scripts`, `singleuse.pl`, `mk-ca-bundle.pl`, `tidy-up`, `lib:` cleanups, `hash`, `urldata`, `slist`, `curlx` and other build or internal-refactor items | curl's own build, packaging and C internals; Curl is a .NET build |
| `pytest`, `runtests`, `test<n>`, `tests`, `testutil`, `processhelp.pm`, `unit<n>`, `test-linter.pl`, `examples` | curl's own tests and their runner; BL-6747 vendors the data and the gap run runs it |
| `docs`, `*.md`, `curl man page`, `SECURITY*`, `VULN-DISCLOSURE-POLICY`, `proto.md`, `SSLCERTS`, `curl_*.md` pages | documents; the manual and `--help` text came with BL-6746 |
| `openssl`, `gtls`, `wolfssl`, `rustls`, `mbedtls`, `sectrust`, `apple sectrust`, `vtls`, `vtls_scache`, `vtls_spack`, `x509`, `x509asn1`, `ech`, `cert-status`, `md5`/`sha256`/`hmac` local crypto, `ed25519`, `curl_sha512_256` | TLS libraries and crypto back ends Curl does not match (Curl's TLS is its own); the OpenSSL common-name change is BL-6745 |
| `libssh`, `libssh2`, `ssh`, `scp: upload reliability`, `SSH` | the SSH back ends curl links; Curl's SSH is hand-built |
| `ldap`, `openldap` | the LDAP libraries; Curl uses the platform's |
| `ngtcp2`, `quic`, `vquic`, `h3` internals, `osslq` | QUIC libraries; Curl's QUIC is hand-built and the fixes are in library glue Curl does not have |
| `memory handling` (`free`, `leak`, `allocation fails`, `refcount`, `atomically`, `thrdpool`, `thrdqueue`) | C memory and thread management |
| performance only (`in linear time`, `in constant time`, `qsort`, `memchr`, `batches`, `in chunks`) | no behaviour change; speed is never matched (CLAUDE.md) |
| `NTLM`, `removed local crypto implementations` | BL-6742, BL-6743 and BL-6744 |
| `curl_global_cleanup`, `curl_easy_setopt.md`, `CURLOPT_*.md` | documents |

Skipped items that are not listed in a prefix above: `api: limit notify scope [378]`,
`API: readonly calls and callbacks [51]` and `multi_ntfy [294]` are libcurl-internal bookkeeping;
`tool_getpass: reserve the VMS password terminator byte [201]` and `tool_help: free the engine list [278]`
are for VMS and memory; `proxy: sort request headers correctly in connect-udp [215]` is reached only by
curl's pytest; `tool_easysrc: stop the toohard loop when adding a line fails [370]` is a memory failure path.

## Fixes with a visible result

### Cookies

| Fix | Disposition |
| --- | --- |
| `cookie: use the last Expires attribute [435]`, `an invalid max-age value should just be ignored [432]`, `ignore path if not starting with slash [433]`, `consider no path set to be "/" [195]` | BL-6761 (cases test31, test3612) |
| `cookie: only consider localhost secure when not proxied [204]`, `check the proxy actually used for the localhost exception [251]` | BL-6762 (cases test392, test382) |
| `cookie: reload complete self-generated cookie jar rows [24]`, `keep manually added cookies live before a transfer [231]` | case test1902 (passes) |
| `cookie: show only the domain in the bad tailmatch message [431]` | BL-6798 (probe: curl 8.24.0 prints only `example.com`, Curl the rest of the header) |
| `cookie: check write errors before replacing the jar [404]`, `detect jar write failures [355]` | Curl: the jar is saved through `FileSystemReplacement.TryReplaceFileAsync` (`CookieStore.cs`), whose `ReplacementFileStream` deletes the temporary file after a failed write and keeps the old jar; probes `-c nodir/j.txt` and `-c NUL` exit 0 and write nothing in both builds (curl logs the failure only after the verbose log is closed) |
| `cookie: cleanups and parse faster [181]`, `have getlist() not touch the source cookie list [248]`, `only sort them if there is more than one [346]`, `retain the old cookie when replacement allocation fails [315]` | skipped: internal, performance, memory |
| `hsts: drop the length check (from live headers) [217]` | case test1862 (passes) |
| `hsts: honor the read-only file flag [263]` | case test1923 (passes) |
| `hsts: merge duplicate entries when copying HSTS cache [338]` | case test1922 (passes) |
| `hsts, altsvc: preserve caches on write errors [410]` | Curl: `HstsCacheFile.cs` and `AltSvcTransferCache.cs` save through the same `TryReplaceFileAsync`, and a failed save leaves the in-memory cache alone; probes `--hsts` and `--alt-svc` in a missing directory, and `--hsts NUL`, exit 0 in both builds |
| `curl: apply --hsts to ipfs:// and ipns:// gateway requests [70]` | BL-6767 (case test722) |
| `altsvc: cap 'ma' values at two years maximum [17]`, `flush origin entries across ALPNs [178]`, `percent-decode the protocol-id before mapping [164]`, `reject invalid destination hostnames [179]` | BL-6773 (cases test1654, test1997) |
| `easy: preserve Alt-Svc flags when duplicating handles [286]` | Curl: `ManagedEasyTransfer.Duplicate` copies the whole `Options` record, `AltSvcCtrl` included (`ManagedEasyTransfer.Lifecycle.cs`); read, not run (BL-6788) |

### Command line

| Fix | Disposition |
| --- | --- |
| `tool: reject malformed transfer counts in --rate [448]` | BL-6781 (case test2471) |
| `tool_paramhlp: reject trailing garbage in seconds arguments [146]`, `tool: parse fractional seconds at millisecond precision [436]` | BL-6781 |
| `tool: scale fractional size limits accurately [450]` | Curl: `CommandLineNumber.ParseSize`; probe `--max-filesize 1.3M` accepts a 1363148-byte file and refuses 1363149 (exit 63), curl 1.3M is 1363148 |
| `tool: reject more than 2 GB of data to URL encode [133]` | BL-6795 (probe: a 2 GiB + 1 byte file exits 2 in curl 8.24.0, Curl exits 26) |
| `tool: preserve absent schemes when appending upload filenames [22]` | case test3980 (passes) |
| `tool: preserve transfer error when Retry-After exceeds retry-max-time [180]` | case test5031 (passes); the matching row of `Documentation/Known-Upstream-Curl-Defects.md` is removed, as it said to |
| `tool: defer etag-save write until transfer completes [365]` | BL-6776 (cases test3038, test3110, test3111, test3112) |
| `tool: honor max-time while reading upload stdin [422]` | cases test3773 (passes) and test3772 (runs on Linux and macOS) |
| `tool: stop reading stdin at the end of a variable range [374]`, `var: honor byte ranges when importing environment variables [425]`, `var: unescape literal braces without a variable substitution [424]` | BL-6764 (cases test786, test790, test428, test2194) |
| `var: free local dynbuf on NUL byte error in varexpand [287]` | skipped: memory |
| `tool_cb_hdr: treat an empty -J filename as no filename [65]` | BL-6786 (case test1210) |
| `tool_cb_hdr: do not truncate existing file on filename-less C-D header [101]` | case test1718 (passes) |
| `tool_cb_wrt: adopt a numbered filename only on success [391]` | BL-6775 (case test1683; test4645 passes) |
| `tool_getparam: keep the old value when a blank argument is rejected [368]` | Curl: not observable, a blank argument is fatal (exit 2, `blank argument where content is expected`) on the command line and in a `-K` file, so the old value is never used; probe `-K` with `request = "PUT"` then `request = ""` gives the same exit and text in both builds |
| `tool_getparam: let --tls-max default work with a minimum TLS version [455]` | case test3240 (fails now) |
| `tool_getparam: preserve field names for empty URL-encoded files [76]` | BL-6766 (cases test1015, test1624) |
| `tool_help: show the manual entry for negated boolean options [442]` | Curl: `curl --help --no-fail-early` prints `    --fail-early` first (probe; test1726 is skipped by the harness's perl filter) |
| `tool_operate: do not auto-resume compressed transfers [323]` | BL-6796 (probe: with `--compressed` curl 8.24.0 retries without a Range header, Curl sends `Range: bytes=4-`) |
| `tool_operate: honor sub-second retry delays in parallel mode [414]` | Curl: probe `--retry 1 --retry-delay 0.6` with and without `-Z` and `--trace-time` shows 0.6 s between the 503 and the retry in both builds |
| `tool_operate: only apply --remote-time to opened output files [331]` | BL-6783 (done: a 304 or unmet condition leaves an existing file's time alone) |
| `tool_operate: preserve transfer failure exit code in parallel mode [298]` | case test3150 (passes) |
| `tool_operate: start --retry-max-time at the first transfer attempt [421]` | case test1610 (passes) |
| `tool_operate: close named upload files on Windows [295]` | case test209 (passes, not yet listed on the ratchet) |
| `tool_progress: count retried transfers once [144]` | BL-6797 (case 3040 replay: curl 8.24.0 ends `100 -- 26 0`, Curl ` 57 -- 15 0`); case 3039 replay ends `100 100 10 6` in both |
| `transfer: start the rate limiters fresh for each transfer [402]` | Curl: probe `--limit-rate 2000` on two 6000-byte URLs in one command, `%{time_total}` 3.04 and 3.01 s (curl 8.24.0), 3.02 and 3.01 s (Curl) |
| `tool_parsecfg: accept indented options and CRLF line endings again [128]`, `count skipped lines in config file line numbers [26]` | BL-6765 (cases test430, test459) |
| `tool_writeout_json: escape bytes that are not UTF-8 [47]` | BL-6774 (case test1671) |
| `write-out: honor --path-as-is for url.path and urle.path [427]` | BL-6763 (case test423) |
| `write-out: collect matching headers across redirect gaps [409]` | case test764 (passes) |
| `write-out: flush before reopening an output file [452]` | case test990 (passes) |
| `tool_getpass: keep the last character when there is no newline [126]` | Curl: `ConsolePasswordPrompt.ReadKeysUntilEnter` keeps what was typed when the input ends (the Windows `_getch` path cannot be driven from a pipe, so not run against curl.exe) |
| `upload-file.md: does not append the filename to a URL with a query [255]` | Curl: the same behaviour as [22]; test3980 passes |
| `curl_fopen: fix dirslash() returning "" for a root-level path [177]`, `ignore fchmod() errors [249]`, `fopen: preserve existing contents until replacement [356]` | Curl: `PhysicalFileSystem.OpenForReplace` takes the directory part of the path with its separator, so a root-level path gets a root-level temporary file; it sets the mode when creating the file and has no `fchmod` to fail; replace-on-close keeps the old contents until the rename, and off Windows the path is opened without truncation first (ADR-1678, BL-6977) (probes of failed saves in the cookie row; a drive-root write was not run) |
| `transfer: accept equal dates for If-Unmodified-Since [345]` | case test3059 (fails now) |
| `parsedate: treat two-digit year 70 as 1970 [359]` | BL-6787 (probe: `-z "Thu, 01-Jan-70 ..."` is read as 2070) |
| `--libcurl`: `curl_mime_headers(): fix ownership handling [403]` | BL-6770 (case test1404) |

### HTTP, proxies and authentication

| Fix | Disposition |
| --- | --- |
| `http: check remote size on resume after 416 [325]` | cases test1156, test1273, test1475 (pass); a size other than the offset ends with exit 33 since BL-7154 |
| `http: ignore location handling in 1xx responses [290]`, `ignore Set-Cookie in 1xx responses [371]`, `ignore several headers in 1xx responses [392]` | cases test1816, test1817 (fail now) |
| `http: reject malformed header terminators [240]` | case test2111 (passes) |
| `http: init 'leading_unfold' for each request [246]` | Curl: probe a response cut off after `X: 1` CRLF and blanks followed by a second URL on the same handle gives exit 0 and the second body in both builds |
| `http_aws_sigv4: encode non-unreserved path characters [339]` | case test2418 (passes) |
| `digest: only percent-encode control codes in quoted values [112]` | BL-6778 (case test3221) |
| `http: do not offer MD5 Digest when MD5 is unavailable [303]`, `digest: clean up challenge state when an algorithm is not built in [369]` | not applicable: Curl always has MD5 |
| `http-proxy: reconnect on non-chunked CONNECT error framing [223]`, `honor timeouts while a CONNECT body arrives [242]` | BL-6777 (cases test2824, test5032) |
| `proxy: authentication header handling [234]` | BL-6799 (probe matrix of Basic, Digest, `-H` and `--proxy-header` Proxy-Authorization, with and without CONNECT: all equal except Digest beside `--proxy-header`) |
| `proxy: fix 0.0.0.0/0 and ::/0 CIDR matching [12]`, `let IPv4 /0 match all addresses [320]`, `remove dead ::/0 check in cidr6_match [308]` | BL-6782 (probe: `--noproxy 0.0.0.0/0` still uses the proxy) |
| `peer: use the given proxy port, fall back to the documented default [152]`, `peer: extract host name punycoded [127]` | BL-6800 (probe: `-x http://127.0.0.1` connects to 1080 in curl 8.24.0, to 80 in Curl); [127] is BL-6801 (`Could not resolve proxy: xn--bcher-kva.example`) |
| `negotiate: close connection on fail if auth was attempted [239]` | BL-6913 (STD-496, ADR-1674): a failure after a token was sent writes the closing line and shuts the connection down; BL-6976 (STD-520, ADR-1677) ties a connection to the credentials it authenticated; BL-7076 (ADR-1757) closes the connection when a `401` carries the final token, so case test4702 passes |
| `connection health check: always on idle connections [175]`, `conncache: poll an idle connection for pending input on every reuse [27]` | case test1701 (fails now) |
| `connection close: additional checks [44]` | cases test3223 to test3226 (pass) |
| `content encoding: reject incomplete zlib streams [75]`, `brotli [165]`, `zstd [233]` | cases test4273, test4271, test4272 (fail now) |
| `sasl: avoid automatic GSSAPI selection with password [367]` | BL-6779 (cases test5033, test5036, test5037) |
| `multi: do not set transfer timers when failing before DO [200]` | cases test1696, test1698 (fail now), test1697 (passes) |
| `connect: bound post-connect blocking connects by their own start [125]`, `connect: tweak the timeout handling [115]` | BL-6808 (probe: `--connect-timeout 1` to 192.0.2.1 prints `Connection timeout after N ms` in curl 8.24.0, Curl `Connection timed out after N milliseconds`); the FTPS data-connection case 1792 is BL-6812; case 1924 reaches only libcurl and is BL-6820 |
| `schannel: fail if there is no TLS enabled protocols [209]`, `TLS: improve the pinned key handling [212]`, `hostcheck: do not strip trailing dot from dNSName/CN [213]` | Curl: probes against the recorder's TLS server give the same exit and text in both builds for `--tlsv1.3 --tls-max 1.2` (2), `--tlsv1.2 --tls-max 1.1` (2), `--tls-max 1.0` (35 schannel SEC_E_UNSUPPORTED_FUNCTION) and ten `--pinnedpubkey` forms (good, bad, two with the second good, file, trailing `;`, wrong length, empty); [213] is BL-6745 |
| `gtls: enforce Extended Key Usage for server certs [147]` | case test2096 (passes) |
| HTTP/2 and HTTP/3 stream handling: `http2: avoid doubling the receive window increase [416]`, `do not deliver response trailers twice [322]`, `do not let a rate limit enlarge the stream window [66]`, `fail the parent transfer on CURL_PUSH_ERROROUT [64]`, `fix refused_stream handling [347]`, `limit shutdown to one receive per pass [332]`, `refuse server push on internal handles [170]`, `set initial origin for pushed streams [182]`, `http3: deliver response trailers as trailers [221]`, `trailers tidy up [260]`, `h3: fix upload handling of EOS [326]` | BL-6811 measured each one by its upstream diff and a unit probe, as no curl on this machine does HTTP/2 at 8.24.0 (WinGet has 8.18.0; the Windows Schannel builds have none): [416] differs, BL-6824 (Curl sends two WINDOW_UPDATEs, 8.24.0 one); [64] differs, BL-6825 (Curl ends the parent with 16, 8.24.0 with 56); [322] Curl (`Http2Http3TrailerProbeTests.ReadToEndAsync_Http2TrailersThenResetNoErrorAndGoAway_KeepsEachTrailerLineOnce`); [66] Curl (`Http2Session.StreamReceiveWindowSizeFor` caps at 10 MiB, pinned by `Cgr281Tests`); [347] Curl (refusal is per attempt on `HttpTransferException.IsStreamRefused`, retried only before the response began: no flag outlives a request); [170] Curl (`Http2Session.OfferPushAsync` resets with CANCEL a push on a stream with no push sink, as DoH and every handle without a push callback); [182] Curl (a pushed transfer is a duplicate of its parent and sends nothing, so its origin is the parent's); [332] not applicable (Curl's `ShutDownAsync` sends the closing frames and reads nothing); [221] and [260] Curl (`Http2Http3TrailerProbeTests.ReadToEndAsync_Http3TrailersAfterTheBody_KeepsThemAsTrailersOutsideTheHead`: trailers go to `TrailerBytes`, never the head, so `set-cookie` and `location` in one take no effect); [326] Curl by reading (`Http3StreamConnection.EndRequestAsync` sends no FIN once the upload is stopped; not probed on the wire). Cases test1700, test1702, test1800, test1801 and test2400 to test2407 reach the HTTP/2 paths the gap run measures; test1801 fails now |

### Protocols other than HTTP

| Fix | Disposition |
| --- | --- |
| `file: reject a -Y range larger than the file [67]`, `cap range download size at the remaining file length [384]`, `detect premature EOF during downloads [321]`, `report download read errors [314]`, `honor transfer timeouts [373]`, `report upload close errors [361]` | BL-6768 (cases test1020, test1558) |
| `sendf: avoid truncating rate-limited file uploads [296]` | BL-6769 (case test1490) |
| `ftp: return the error from an invalid range on download [21]` | BL-6771 (case test1449) |
| `ftp: stop sending QUIT [197]` | BL-6760 |
| `ftplistparser: do not take the newline after the "total" line as a file type [203]` | case test1719 (passes) |
| `ftplistparser: cap the max amount of wildcard entries [111]` | BL-6802 (source only: the tool never sets CURLOPT_WILDCARDMATCH) |
| `imap: fail on multiple literals in custom FETCH response [121]` | BL-6803 (probe: curl 8.24.0 exits 8 with `Multiple literals in FETCH response`, Curl exits 0) |
| `pop3: report premature EOF [372]` | BL-6804 (probe: curl 8.24.0 exits 18 `POP3 response ended before the end-of-body marker`, Curl exits 0) |
| `smtp: avoid signed overflow in dot-stuffing [142]` | BL-6772 (case test1520) |
| `mqtt: reject unexpected zero-length packets [438]`, `verify CONNACK fixed header byte [439]`, `resume reading a fragmented SUBACK [351]` | BL-6784 (units unit4998 and unit4999 have no port; probe: CONNACK `21 02 00 00` is accepted) |
| `tftp: accept a zero tsize in OACK [330]`, `resend DATA packet on repeated OACK [382]` | cases test2785, test3774 (pass) |
| `telnet: return errors when poll or reading the input fails [130]` | case test1695 (fails now) |
| `rtsp: refuse doing uploads with CRLF conversions [20]` | case test2622 (fails now) |
| `rtsp: store received session Ids separately [283]` | Curl: CLI probe of three RTSP URLs in one command sends the same request bytes in both builds (no Session on later URLs); the libcurl API half (`curl_easy_reset` keeps a learned Session ID) is BL-6825 |
| `scp: refuse uploads with CRLF conversion [316]` | case test694 (fails now) |
| `sftp: honor --ftp-create-dirs [426]`, `libssh2: make the knownhost name check also verify length [19]` | BL-6805 (source only: no sshd here); [19] is BL-6806 (cases 3990 and 3991, source only) |
| `ws: collect the whole PING payload before the automatic PONG [207]` | case test2724 (fails now) |
| `ws: reject a new CURLWS_OFFSET frame smaller than the buffer [423]`, `flush automatic PONG before receive would block [443]`, `fix stalls and progress accounting with queued control frames [407]` | case test2313 (passes) |
| `ws: set seen_close only after the whole CLOSE frame [124]` | case test2312 (passes) |
| `websockets: extend connecting phase [327]` | BL-6807 (probe: a server that never answers the upgrade ends at the connect timeout, 1005 ms, in curl 8.24.0 and only at `-m`, 6057 ms, in Curl) |

### URL parsing

| Fix | Disposition |
| --- | --- |
| `urlapi: check host for bad content after IDN decode [18]`, `copy whole path segments in dedotdotify() [113]`, `do not add the zone id twice to a set IPv6 host [59]`, `make zoneids starting with 25 to work [168]`, `normalize IPv6 addresses regardless of input length [358]`, `require IPv6 host closing bracket at the end [364]`, `encode login separators for schemes with options [441]` | Curl: `Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/CurlUrl.cs`; probes with `-w '%{url.host} %{url.zoneid} %{url.path} %{url.user} %{url.options}'`: `[::1%2525abc]` gives zone `25abc`, `[0:0:0:0:0:0:0:1]` gives `[::1]`, `/a/../../b/./c` gives `/b/c`, `[::1]x` exits 3, `ünicode%2fx.com` exits 3, `imap://u%3Bser;auth=PLAIN@` keeps `u%3Bser` and `auth=PLAIN` |
| `urlapi: do not pass a NULL path to printf for file URLs [48]` | skipped: memory |
| `getinfo: clarify invalid URL handling for CURLINFO_EFFECTIVE_URL [90]` | case test1990 (passes) |
| `vdns: propagate an application-aborted HTTPS RR resolve [405]` | cases test2786, test464 (pass) |
| `curl_memrchr: keep reverse searches within the buffer [35]` | not applicable: internal helper |
| `file`/FTP range text (`Curl_range`) | Curl: `Transfer/Core/Curl.Core.UnitLibrary/ByteRangeParser.cs` and its tests; test1694 has no port, and `-r` over `file://` gives the same exit codes and bytes as curl 8.22.0 for every row of unit1694 (probe: `NotANumber`, `-0`, `130-50`, ` 126`, ` 113-` exit 33; `125`, `101-` read from the offset) |

## Not yet measured

None. BL-6785 measured the rows that were listed here on 2026-12-16 with the Git for Windows 2.98.0-rc2 ucrt64 curl.exe (8.24.0, Schannel) and this repository's curl.exe (including BL-6783), through Record-CurlExchange.ps1 and loopback servers; each row above names its probe or its task. Also probed, from the BL-6785 list of doubts:

- -R -z <date> -o existing.file: a 304, a 200 with an older Last-Modified and a 404 leave the file's time as it was in curl 8.24.0 and, after BL-6783, in Curl; a 200 with a newer Last-Modified stamps it in both.
- --etag-save to NUL exits 0 in both; to a named pipe curl 8.24.0 writes the ETag and exits 0, Curl exits 23: BL-6810.
- SASL DIGEST-MD5 quoting: a double quote in the user name is backslash-escaped by curl 8.24.0, not by Curl: BL-6809; non-ASCII bytes are raw and a TAB exits 43 in both.
- Set-Cookie: Max-Age=bb after a valid Max-Age, and Max-Age=5x or an empty one: cookie jar lines are the same in both builds.
- Cookie bad-tailmatch message: BL-6798.
- CN-only certificate error ordering with OpenSSL: not measurable here, no OpenSSL curl 8.24.0 exists on this host (WSL Ubuntu has curl 8.18.0, no compiler or OpenSSL headers).

## Libcurl API

BL-6788 read each upstream change against `Libcurl` and the engine behind it, and ran the ones that
needed no network. "probed" means a unit test ran on 2026-12-16; "read" means the code was read and not
run. They have no case the gap run can run.

| Fix | Disposition |
| --- | --- |
| `easy: clear pending resolve entries on reset [202]` | Curl: `Reset()` rebuilds `Options` (the `--resolve` list is an option), and the DNS cache is the engine's, kept, as upstream's unit1607 expects; read |
| `easy: preserve rate limits when duplicating handles [285]`, `easy: preserve Alt-Svc flags when duplicating handles [286]` | Curl: `Duplicate()` copies `Options`, which holds the speed limits and `AltSvcCtrl` (`ManagedEasyTransfer.Lifecycle.cs`); read |
| `curl_easy_reset: deny while added to multi [401]` | BL-6825 |
| `multi: return the error from curl_multi_socket_all [131]` | BL-6819 (Libcurl has no `curl_multi_socket_all`) |
| `multi: undo the counters when curl_multi_add_handle fails [30]`, `multi: disconnect conn if available in add_handle [188]` | BL-6826 (probed: after a failed add `TransfersRunning` is 1, not 0) |
| `multi: do not fail a completed connect because perform was called late [406]` | skipped: Curl's multi handle lets each transfer's own perform run on and never fails a connect at a late call (`IsSettled`, `ManagedMultiTransfer.MovingOn.cs`); the queued-transfer half, case 1924, is BL-6820 |
| `multi_ev: return error when Curl_multi_pollset fails [354]` | skipped: C event-loop internals, Curl has no pollset |
| `http: detach borrowed headers from mime part on error [264]`, `setopt: clear the headers from MIME when set [377]` | Curl: no borrowed pointer exists; `CurlMimePart.SetHeaders` copies the lines and `CURLOPT_HTTPHEADER` is a separate option, so neither can leave the other dangling; read |
| `curl_mime_headers(): fix ownership handling [85dbcf59db]` | Curl: headers are always copied and `take_ownership` has no counterpart (`CurlMimePart.SetHeaders`); read |
| `setopt: keep a paused transfer paused when the speed limit is changed [63]` | Curl: the pause is `pauseGate`, set only by `Pause()`; the speed-limit setters change `Options` alone (`ManagedEasyTransfer.Lifecycle.cs`); read |
| `urlapi: return a blank user blank even with CURLU_URLENCODE [166]` | Curl: probed, `ManagedCurlUrlHandleTests.BlankUser.cs` (`https://@example.com` gives an empty user with and without `CURLU_URLENCODE`) |
| `formdata: reject file parts without a file in formadd_check [266]` | Curl: `FormPost.Complete` answers `Incomplete` for a field with no value; read |
| `formdata: reject NULL filename and buffer name options [129]` | BL-6821 (a NULL name after a name was set answers `OptionTwice`, not `Null`) |
| `mime: limit reads to the declared part size [375]`, `mime: propagate file read errors [337]`, `mime: report premature EOF in part data [379]` | BL-6822 |
| `mime: validate subparts before freeing the part's content [319]` | Curl: `ManagedMimePartBuilder.SetSubParts` and `CurlMimePart.SetSubParts` check first and free the old content only on success; read |
| `mprintf: do not cap integer precision at the work buffer size [261]`, `mprintf: reject a '*' width followed by digits [259]` | BL-6824 (probed: `%.400d` gives 325 characters, not 400; `%*128d` throws `IndexOutOfRangeException`) |
| `strequal: stop at the byte limit in curl_strnequal [396]` | Curl: probed, `CurlStringsTests.StrNEqualLimit.cs` (a limit of the text's length needs no terminator, a limit of 0 matches) |
| `cw-out: pausing 0-len write [362]`, `cw-pause: only pass EOS with the last flushed piece [57]`, `cw-pause: return error from failed EOS write in flush [352]`, `writer: make pauses take effect immediately [307]` | skipped: C writer-chain buffering; Curl pauses through one `pauseGate` and has no writer chain, EOS flag or zero-length body write; read |
| `headers: clear headerout when the header list is reset [237]` | Curl: `TransferHeaderStore.Clear` empties the anchors, so a header of an earlier transfer gives no next header (upstream case 1949); read |
| `doh: inherit the CURLOPT_DNS_* options from the mother transfer [82]` | BL-6823 |
| `share: connection pool shutdowns [28]`, `share: use curl_refcount and change checks [408]` | BL-6780 (case test1554) |
## Cases that fail now and are not on the ratchet

Besides the cases named above, these changed or new cases fail with this build and were never on
the ratchet at 8.23.0 or are new, so the gap run (BL-6749) files them: test590 (the proxy request
line carries an absolute URL), test594 (FTP multi PORT upload does not finish), test1801 (HTTP/2
upgrade request headers), and every "fails now" case named in the tables.

## Upstream defects recorded

None added. The Surly book row of `Documentation/Known-Upstream-Curl-Defects.md` (a 429 with
`Retry-After` over `--retry-max-time` and `-f`) was kept until 8.24.0 and is removed now: curl 8.24.0
exits 22 as Curl does, and test5031 passes.
