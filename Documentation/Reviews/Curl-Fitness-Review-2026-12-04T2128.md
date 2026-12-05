# Curl Fitness Review — 2026-12-04T2128

An outside fitness review of the .NET curl port against the original C curl.
This file is written to be handed to the .NET Curl repository's AI. **Every finding below is a
self-contained remediation task**: it has the repro, expected and actual behavior, likely location, and an acceptance check.

## Run header

| Item | Value |
| --- | --- |
| Run timestamp | 2026-12-04 21:28 (local; testing ran 20:39–21:25) |
| Repository reviewed | https://github.com/StewartScottRogers/Curl |
| Commit reviewed | `10825506c72102eb7b2edd69e48aa930282022aa` ("Merge pull request #463 from StewartScottRogers/move/nested-layout"), 401 commits after the previous review's `12af970`. This commit moved every project folder on disk under its solution-folder path (ADR-1540); source locations below use the new nested paths. |
| Binaries tested | Official `preview` release `curl-win-x64.zip` and `curl-linux-x64.tar.gz` (SHA256SUMS verified; release `targetCommitish` = `1082550`). Both report `curl 8.23.0`. |
| Target version | The port retargeted from curl 8.22.0 to **curl 8.23.0** on 2026-12-02 (ADR-1528, `Gap/Baselines/target.json`). This review follows the new target. |
| Primary reference (Part A) | REF1: Windows' own `C:\Windows\System32\curl.exe` **8.23.0** (Schannel, WinLDAP, Unicode build). It has no brotli, zstd, libssh2 (scp/sftp), PSL, NTLM, HTTP/2 or HTTP/3. |
| Secondary references | REF2: Git for Windows `curl.exe` 8.22.0 (Schannel, Debug build; debug-only lines ignored), used only where REF1 lacks the feature (brotli, zstd, SFTP/SCP, SASL NTLM). REF3: WSL Ubuntu curl 8.18.0 (OpenSSL) for the Linux build, HTTP/2, LDAP and Kerberos; differences from 8.23.0 were checked against curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`. HTTP/3 references: byo-curl 8.23.0, Fedora curl 8.21, Debian curl 8.24.0~rc2, in containers. |
| Platforms | Windows 11 x64 (all areas). Linux x64 under WSL Ubuntu: TLS trust, CRLs, OCSP stapling, DoH, LDAP, Kerberos, HTTP proxies and auth, HTTP/2, HTTP/3, no-clobber, FIFOs, FTP/FTPS, SFTP, SMTP/IMAP, MQTT, smb, `CURL_EXTENSIONS=0`, and Part B reruns. |
| Test servers | Pinned, smoke-tested real servers from the review workspace's `TestServers.md`, including the Medium round added 2026-12-04: ProFTPD, fclairamb ftpserver, pyftpdlib, Erlang ssh, wolfSSH, Dropbear, atftpd, GNU Dico, James, docker-mailserver, OpenSMTPD, mox, Cyrus test server, glauth, lldap, OpenLDAP 2.6, BIND 9, Knot Resolver, AdGuard Home, FlashMQ, HiveMQ, Artemis, RabbitMQ MQTT, NanoMQ, SRS, Rainbow, step-ca, openssl-tls, tlsattacker, nginx ML-DSA, OpenLiteSpeed, 3proxy, Dante, wiremock, psf-httpbin, nghttp2, valkey/redis/dragonfly/kvrocks/garnet, zot/olareg/registry 3, Qpid/LavinMQ/ActiveMQ, Tigase, Garage, versitygw, gcpemu, xandikos, rclone, bitcoind, geth, WireGuard, the OHTTP relay and gateways, modoh; plus the earlier set (Caddy, Traefik, lighttpd, httpbun, gost, squid, Samba, impacket, Exim, Dovecot, OpenDJ, krb5 + apache-gssapi, Strimzi + Keycloak, Azurite, oidc-provider, nchan and others) and Python mocks for malformed replies. |
| Scope | Functional behavior only. Speed, memory and binary size are never reported. |

### Counts

| Part | Critical | High | Medium | Low | Total |
| --- | --- | --- | --- | --- | --- |
| A — Original C curl protocols (`STD-`) | 0 | 1 | 6 | 18 | 25 |
| B — .NET extended protocols and extension options (`EXT-`) | 0 | 0 | 6 | 6 | 12 |

About 2,000 differential and spec cases were run by 6 parallel reviewers (Windows TLS ~190, Linux TLS/DoH/LDAP ~320, HTTP/CLI/proxies ~600, file transfer and mail ~345, extended protocols ~260, extension options ~280). All findings are **Confirmed** (reproduced at least twice) unless a finding says Probable.
The orchestrator independently re-reproduced the one High finding (STD-287) against a second server.

Numbering: new findings continue from the previous report (STD-279 onward, EXT-141 onward). Partly fixed and unfixed findings keep their old IDs (STD-250, STD-253, STD-269, STD-271).

### Release readiness verdict

**Not ready for a public release yet — one High (STD-287) and three credential or privacy weakenings remain, but every previous blocker and every previous "before drop-in" item is fixed.** Of the 43 findings in the previous report, **39 are fixed** (one of them, STD-268, no longer applies after the 8.23.0 retarget), 3 are partly fixed and 1 is not fixed (all four Low or Medium diagnostics).
The new findings cluster in two places: **curl 8.23.0 changes the retarget (ADR-1528) did not carry over** (STD-287 Secure-cookie values, STD-289 `-J` through a proxy, STD-290 long `--create-dirs` paths, STD-291/292 no-clobber numbering, STD-288 credential stripping in write-out), and **extension options that had not met real servers before** (`--cache-dir`, `--webdav-sync`, `--odoh-*`, `--masque`). The folder move (ADR-1540) caused no functional regression: help text, `--manual`, embedded CA and PSL data all behave as before; only `Documentation/Protocols.md` links broke (EXT-144).
After the blockers below are fixed, the port is fit for a **public preview**. It is not yet fit for a "drop-in replacement" claim until the second table is fixed too.

**Blockers — fix before any public release (security):**

| ID | Severity | Problem |
| --- | --- | --- |
| STD-287 | High | A `Set-Cookie` `Secure=1` (attribute with a value) is ignored, so the Secure cookie is sent over plain HTTP |
| STD-288 | Medium | `%{url_effective}` / `%{redirect_url}` print URL credentials that curl strips (credentials end up in logs) |
| EXT-147 | Medium | `--cache-dir` serves one user's authenticated response to a request with other, wrong or no credentials |
| EXT-150 | Medium | `--masque` resolves every HTTP/3 target name locally, so the privacy proxy does not hide the visited host names |

**Before claiming drop-in — data loss or silent wrong operation:**

| ID | Problem |
| --- | --- |
| EXT-141 | smb `-C -` appends the whole file to the partial file (corrupt output) and `-r` returns the whole file, exit 0 |
| EXT-146 | `--cache-dir` keeps serving a stored GET after a PUT/POST/DELETE to the same URL, exit 0 |
| EXT-148 | Windows `--webdav-sync` writes `x.txt.` onto `x.txt` (names ending in dot/space) and creates `CON` files, exit 0 |
| STD-286 | Windows: non-ASCII arguments become `?` in URLs, headers, bodies and file names (Probable: depends on whether the reference 8.23.0 Windows build is Unicode) |

**Previous blockers (report 2026-12-02T1448), status now:** all FIXED — STD-245, STD-246, STD-247, STD-248, STD-249, EXT-133, STD-259.
**Previous "before drop-in" items:** all FIXED — STD-275, EXT-134, EXT-135, EXT-136.

**Strengths:**
- Windows TLS (~190): OCSP below an intermediate anchor (11 responder kinds, proxy and best-effort variants), name constraints on intermediates (DNS, IP, email, UPN, dirName, registeredID), step-ca CRLs, legacy TLS 1.0/1.1, `--cert-status`, tlsattacker malformed handshakes, ML-DSA chains and `--pinnedpubkey` all match curl 8.23.0, error text included.
- Linux TLS, DoH and LDAP (~320): CRL scope, indirect CRLs and unknown critical extensions now match OpenSSL exactly; 17 OCSP staple variants; DoH on four servers; LDAP byte-for-byte on four servers including StartTLS and referrals; Kerberos `--negotiate` gets a mutual-auth AP-REP.
- HTTP/CLI (~600): all 13 previous findings fixed, including HTTP/3 downloads (STD-273, now 1–2 MB on Caddy, Traefik and OpenLiteSpeed) and `-Z` header files; 35 malformed HTTP/1.1 replies, Digest variants, SOCKS4/4a/5 through two servers, nghttp2 odd settings and `--manual`/`--help` match 8.23.0.
- File transfer and mail (~345): FTP/FTPS across four servers (ACCT, MS-DOS LIST, implicit FTPS), SFTP across six SSH stacks, MQTT on five brokers, mail on seven servers; `--ssl-reqd` never sends credentials in clear.
- Part B (~540): every previous EXT finding fixed; with `CURL_EXTENSIONS=0` all 93 extension options are refused and smb answers exactly as 8.23.0; OCI digest checks, s3/gs/az refuse to follow redirects with credentials, OAuth2 device flow, DPoP, SSE, JSON-RPC, WireGuard `AllowedIPs`, OHTTP through a real relay and Privacy Pass all behave as documented.

**Limits of this verdict:**
- Windows x64 tested in full; Linux x64 tested for the areas in the run header. macOS and arm64 were not tested.
- REF1 is Windows' own curl 8.23.0. The port's gap office names Git for Windows' curl 8.23.0 as its reference (ADR-1528); that build was not available on the review machine (Git still ships 8.22.0 here). STD-286 depends on that difference.
- Not tested: smbs, rediss/cluster, bifromq, the Event Hubs Kafka emulator, the webtransport server, grpcs, mcp auth mode, abfs Data Lake, the plugin protocol, a positive `--masque` and ODoH run (blocked by EXT-149/150 and HTTP/3-only proxies), `--httpsig-*` against httpsig-verify, PFX and certificate-store client certificates on Windows, HAProxy as a proxy, squid NTLM, the alt-svc HTTP/3 upgrade, RTSP beyond OPTIONS, TFTP against a real server, Telnet ordering.
- Observed, not reported: under `-Z`, `-D` keeps header blocks in completion order; gcpemu rejected both the port's and Git curl's SigV4 with a fresh key (emulator setup); an Erlang SFTP `-C -` with the full file already present truncates the remote file with REF2 too (server behaviour).

**Bar for "drop-in replacement":** a review with 0 Critical, 0 High and no data-loss findings, run on Windows and at least one Linux build.

### Previous findings, status (report 2026-12-02T1448)

- **FIXED (38):** STD-238, STD-245, STD-246, STD-247, STD-248, STD-249, STD-251, STD-252, STD-254, STD-255, STD-256, STD-257, STD-258, STD-259, STD-260, STD-261, STD-262, STD-263, STD-264, STD-265, STD-266, STD-267, STD-270, STD-272, STD-273, STD-274, STD-275, STD-276, STD-277, STD-278, EXT-133, EXT-134, EXT-135, EXT-136, EXT-137, EXT-138, EXT-139, EXT-140.
- **NO LONGER APPLIES (1):** STD-268. ADR-1536 (8.23.0 target) removed the exit-2 "Could not find a known_hosts file" path; every transfer without `known_hosts` now exits 60, as WSL curl 8.18 and the 8.23.0 container do.
- **PARTLY FIXED (3):** STD-250 (fixed with revocation checking off only), STD-269 (SFTP pretransfer and MQTT-timeout timings remain), STD-271 (failed IMAP fetch starttransfer remains). Updated below.
- **NOT FIXED (1):** STD-253 (TLS 1.3 client-certificate refusal text). Updated below.
- Earlier fixes spot-checked and still fixed: STD-161, STD-215, STD-218, STD-231, STD-234, STD-235.

### Protocol classification (read from `Documentation/Protocols.md` and `Extended/Protocols/` at this commit)

- **Original (Part A):** dict, file, ftp/ftps, gopher/gophers, http/https (plus ipfs/ipns gateway rewrite), imap/imaps, ldap/ldaps, mqtt/mqtts, pop3/pop3s, rtsp, smtp/smtps, scp/sftp, telnet, tftp, ws/wss. **Changed:** smb/smbs left this list (curl 8.23.0 dropped SMB; ADR-1528).
- **Extended (Part B):** amqp/amqps, amqp1/amqp1s, az/abfs/abfss, coap/coaps, dns, gs, grpc/grpcs, kafka/kafkas, mcp/mcps/mcp+stdio, mqtt5/mqtt5s/mqtt5+ws, nats/natss, oci, plugin (`curl-proto-<scheme>` helpers on PATH), redis/rediss, s3, signalr/signalrs, **smb/smbs (new: `Curl.Extended.Protocol.Smb`, ADR-1528)**, socketio/socketios, stomp/stomps, webtransport, xmpp/xmpps.
- **Extension options (Part B):** the options listed by `curl --extended-help` (`Curl.Extension.*` libraries), plus the port-only `--ai-help`, `--extended-help`, `--log-level` and `--log-file`. `--httpsig-*` is curl's own option and is judged in Part A.

## Part A — Original C curl protocols

Ordered by severity (High, Medium, Low). Reference: REF1 = `C:\Windows\System32\curl.exe` 8.23.0 unless a finding names another.

### STD-287: a `Set-Cookie` `Secure` or `HttpOnly` attribute that carries a value is ignored, so a Secure cookie is sent over plain HTTP

- **Severity:** High (security weakening: a Secure cookie leaks over cleartext) · **Confidence:** Confirmed (reviewer: Windows 2 runs, Linux 1; re-verified independently with a second server) · **Area:** cookies; a curl 8.23.0 change ("cookie: accept and ignore values for 'secure' and 'httponly'")
- **Server (any of):** wiremock `wiremock/wiremock:3.13.2-alpine --https-port 8443` with HTTP on `127.0.0.1:39345`, HTTPS on `127.0.0.1:39346`, mapping `GET /setsec` → header `Set-Cookie: sid=SECRET; Secure=1; Path=/` and `GET /show` → body `cookie={{request.headers.Cookie}}` (response-template); or a ~15-line Python `http.server` pair (HTTPS port answering `/set` with `Set-Cookie: sid=SECRET; Secure=1; Path=/` and `Set-Cookie: h=1; HttpOnly=yes; Path=/`, HTTP port echoing the `Cookie` header).
- **Repro:** `curl -s -k --ssl-no-revoke -c jar --resolve w.test:39346:127.0.0.1 https://w.test:39346/setsec -o NUL --next -b jar --resolve w.test:39345:127.0.0.1 http://w.test:39345/show` (use a non-localhost name: curl treats `localhost` as a secure context and sends Secure cookies there over HTTP).
- **Expected (REF1 `C:\Windows\System32\curl.exe` 8.23.0):** prints `cookie=` (no Secure cookie over HTTP). The jar line is `w.test FALSE / TRUE 0 sid SECRET`; `HttpOnly=yes` produces a `#HttpOnly_w.test …` line.
- **Actual (.NET, Windows and Linux):** prints `cookie=sid=SECRET`; the jar has `FALSE` in the secure column; `HttpOnly=yes` / `HttpOnly=1` and `Secure=` (empty value) are dropped too. Git for Windows curl 8.22.0 behaves like the port: this 8.23.0 change was missed in the retarget (ADR-1528).
- **Likely location:** `Transfer/Cookies/Curl.Cookies.UnitLibrary/SetCookieParser.cs`, around lines 390–392: `secure` and `httponly` are flags only when `part.BlankBeforeEquals`; treat them as flags whatever value follows `=`.
- **Acceptance check:** the repro prints `cookie=`, and `-c -` shows `TRUE` in the secure column and a `#HttpOnly_` prefix for `Secure=yes` and `HttpOnly=1`.

### STD-250 (PARTLY FIXED): TLS 1.2 server that requires a client certificate, none sent, with revocation checking on: exit 60 "revocation status is unknown" instead of exit 35

- **Severity:** Medium · **Confidence:** Confirmed (direct 3 runs, proxy 2 runs) · **Area:** HTTPS and HTTPS-proxy client-certificate failure, Windows build
- **Status:** the previous report's case now matches when revocation checking is off (`--ssl-no-revoke` / `--proxy-insecure`); it still fails with the default revocation check, direct and through an HTTPS proxy.
- **Server:** a Python `ssl` server on `127.0.0.1:39061`: `PROTOCOL_TLS_SERVER`, `maximum_version=TLSv1_2`, `verify_mode=CERT_REQUIRED`, `load_verify_locations(root.pem)`; certificate: leaf issued by a self-signed `root.pem`, SAN `localhost, 127.0.0.1, ::1`, no CDP and no AIA.
- **Repro:** `curl -sS --cacert root.pem https://localhost:39061/` and `curl -sS -x https://localhost:39061 --proxy-cacert root.pem http://target.invalid/`
- **Expected (REF1 `C:\Windows\System32\curl.exe` 8.23.0), both:** `curl: (35) schannel: next InitializeSecurityContext failed: SEC_E_ILLEGAL_MESSAGE (0x80090326) - This error usually occurs when a fatal SSL/TLS alert is received (e.g. handshake failed). More detail may be available in the Windows System event log.`, exit 35 (the server's alert ends the handshake before curl judges anything).
- **Actual (.NET Windows), both:** `curl: (60) schannel: the revocation status is unknown` plus the exit-60 help text, exit 60. With `--ssl-no-revoke` (direct) or `--proxy-insecure` (proxy) the port matches REF1.
- **Likely location:** the early server-certificate verdict taken when the client certificate is requested (BL-5822 / STD-174, extended by BL-6210) in `Transfer/Networking/Curl.Networking.UnitLibrary/SslStreamTlsProvider.cs` and `ServerCertificateVerification.cs` / `ServerCertificateVerification.ChainErrors.cs`. That verdict includes the revocation result and wins even though the server then alerts. For the Schannel build a pre-alert revocation or chain verdict must not win over the handshake alert.
- **Acceptance check:** both repros exit 35 with the SEC_E_ILLEGAL_MESSAGE text above; with a client certificate the server accepts and an unreachable revocation source, the default check still exits 60 "the revocation status is unknown".

### STD-282: a server alert that Schannel reports as SEC_E_UNTRUSTED_ROOT during the handshake gives exit 35; curl gives exit 60

- **Severity:** Medium (wrong exit-code class: a handshake failure is reported where curl reports a peer-verification failure) · **Confidence:** Confirmed (3 runs) · **Area:** HTTPS handshake error mapping, Windows build
- **Server:** a Python `ssl` server on `127.0.0.1:39061`: `PROTOCOL_TLS_SERVER`, `maximum_version=TLSv1_2`, `verify_mode=CERT_REQUIRED`, `load_verify_locations(root.pem)`, certificate = a leaf issued by the self-signed `root.pem`, SAN `localhost, 127.0.0.1, ::1`, no CDP and no AIA. With `--ssl-auto-client-cert` Schannel presents a certificate from the user store; the server rejects it with the `unknown_ca` alert, which Schannel reports as SEC_E_UNTRUSTED_ROOT.
- **Repro:** `curl -sS --ssl-no-revoke --ssl-auto-client-cert -k https://localhost:39061/` (same with `--cacert root.pem` instead of `-k`)
- **Expected (REF1 8.23.0; Git curl 8.22 the same):** `curl: (60) schannel: SEC_E_UNTRUSTED_ROOT (0x80090325) - The certificate chain was issued by an authority that is not trusted.` plus the exit-60 help text, exit 60 — even under `-k`.
- **Actual (.NET Windows):** `curl: (35) schannel: next InitializeSecurityContext failed: SEC_E_UNTRUSTED_ROOT (0x80090325) - The certificate chain was issued by an authority that is not trusted.`, exit 35.
- **Likely location:** `Transfer/Networking/Curl.Networking.UnitLibrary/TlsFailureMessages.cs`, `SchannelSslConnectError`, which formats every non-ILLEGAL_MESSAGE status as `next InitializeSecurityContext failed: …` with exit 35. curl's `schannel_connect_step2` maps a handshake status of SEC_E_UNTRUSTED_ROOT to `failf("schannel: %s")` and CURLE_PEER_FAILED_VERIFICATION (60); check SEC_E_WRONG_PRINCIPAL and SEC_E_CERT_EXPIRED the same way.
- **Acceptance check:** the repro prints `curl: (60) schannel: SEC_E_UNTRUSTED_ROOT (0x80090325) - The certificate chain was issued by an authority that is not trusted.` and exits 60.

### STD-286: Windows: non-ASCII command-line arguments are converted to the ANSI code page, so they become `?` (URLs, headers, bodies and file names corrupted), and `-V` lacks `Unicode`

- **Severity:** Medium (silent data corruption and wrong file names) · **Confidence:** Probable as a defect (the behaviour is Confirmed, 2 runs; it depends on which curl 8.23.0 Windows build is the reference) · **Area:** Windows argument decoding, `-V`
- **Repro (echo server on 127.0.0.1:P):**
  ```
  curl -s -d "v=日本" -H "X-J: 日本" "http://127.0.0.1:P/echo?q=日本"
  curl -sS -o "日本.txt" http://127.0.0.1:P/anything/x
  curl -sS --create-dirs -o "日本/語/f.txt" http://127.0.0.1:P/anything/x
  curl -V
  ```
- **Expected (REF1 `C:\Windows\System32\curl.exe` 8.23.0, a Unicode build):** query, header and body sent as UTF-8 (`e6 97 a5 e6 9c ac`); files `日本.txt` and `日本\語\f.txt`; `-V` Features: `alt-svc AsynchDNS HSTS HTTPS-proxy IDN IPv6 Kerberos Largefile libz SPNEGO SSL SSPI threadsafe Unicode UnixSockets`.
- **Actual (.NET Windows):** sent as `??` (and `é` as Latin-1 byte 0xE9); files `__.txt` and `__\_\f.txt`; `--output-dir "od/日本"` fails with `Error creating directory od/??`, exit 23; `-V` has no `Unicode`. The Linux build sends UTF-8 correctly.
- **Caveat:** this is deliberate in the port (ADR-0838; ADR-0021 leaves `Unicode` out of `-V` because the measured mingw build did not print it) and matches Git for Windows curl 8.22.0, which is not a Unicode build. ADR-1528 names Git for Windows' curl 8.23.0 as the gap reference. If that build is also non-Unicode, record the choice explicitly; if it is Unicode (as Windows' own 8.23.0 is), this is a defect.
- **Likely location:** `Hosts/Curl/Curl.Console/AnsiCodePageArguments.cs` (use the UTF-16 arguments converted to UTF-8); `CommandLine/Cli/Curl.Cli.UnitLibrary/CurlVersionText.cs`, `WindowsFeaturesLine`.
- **Acceptance check:** the echo shows UTF-8 bytes `e6 97 a5 e6 9c ac`, `日本.txt` is created, and `curl -V` lists `Unicode` between `threadsafe` and `UnixSockets` — or an ADR records that the reference Git for Windows 8.23.0 build is non-Unicode and does the same.

### STD-288: `%{url_effective}` and `%{redirect_url}` include URL credentials; curl strips them

- **Severity:** Medium (credentials printed into logs and scripts) · **Confidence:** Confirmed (Windows 2 runs, Linux 1) · **Area:** write-out
- **Repro:** (1) `curl -sS -o NUL -w "[%{url_effective}|%{url}]" http://u:p@127.0.0.1:P/get`; (2) a mock answering `302` with `Location: http://user:secret@127.0.0.1:P/get`: `curl -sS -o NUL -w "[%{redirect_url}]" <mock>`, then `curl -sS -L -o NUL -w "[%{url_effective}]" <mock>`; also `%{json}`.
- **Expected (REF1 8.23.0; byo-curl 8.23.0 and WSL 8.18 the same):** (1) `[http://127.0.0.1:P/get|http://u:p@127.0.0.1:P/get]`; (2) `[http://127.0.0.1:P/get]` for both; `"url_effective"` in `%{json}` has no credentials.
- **Actual (.NET, Windows and Linux):** `http://u:p@127.0.0.1:P/get` and `http://user:secret@127.0.0.1:P/get` in every case.
- **Likely location:** `Hosts/Curl/Curl.Console/EasyHandleWriteOutInfo.cs` (`RedirectUrl`, effective URL) and `CommandLine/Output/Curl.Output.UnitLibrary/TransferWriteOutVariables.cs`: drop the userinfo from `url_effective` and `redirect_url`; keep it in `%{url}`.
- **Acceptance check:** both repros print the REF1 strings above.

### STD-289: `-J` through a proxy tunnel does not suppress the CONNECT response: the download fails with exit 23 under the wrong name, and `-D` gets the CONNECT headers

- **Severity:** Medium (a common `-OJ` download through a proxy fails) · **Confidence:** Confirmed (Windows 2 runs, Linux 1) · **Area:** `-J` with proxies; a curl 8.23.0 change ("getparam: switch off CONNECT headers when using -J")
- **Servers:** `gogost/gost:3.3.3 -L http://:8080` published on `127.0.0.1:39323`; wiremock (network alias `wm`) with `GET /cd` → `Content-Disposition: attachment; filename=cd.txt`, body `payload`; go-httpbin (alias `httpbin`) on the same Docker network.
- **Repro:**
  ```
  (a) curl -sS -k --ssl-no-revoke -x http://127.0.0.1:39323 -OJ -i https://wm:8443/cd
  (b) curl -sS -x http://127.0.0.1:39323 -p -OJ -i "http://httpbin:8080/response-headers?Content-Disposition=attachment%3B%20filename%3Dcd.txt"
  (c) as (a) with -OJ -D hd.txt instead of -i
  ```
- **Expected (REF1 8.23.0):** (a) and (b) write `cd.txt` starting `HTTP/1.1 200 OK`, exit 0; (c) `hd.txt` has no `HTTP/1.1 200 Connection established` block.
- **Actual (.NET, Windows and Linux):** (a)/(b) write a file named after the URL (`cd` / `response-headers`) holding only `HTTP/1.1 200 Connection established` / `Proxy-Agent: gost/3.0`, then `curl: (23) client returned ERROR on write of 50 bytes`, exit 23, no `cd.txt`; (c) the CONNECT block is written first. Git curl 8.22.0 behaves like the port (an 8.23.0 change missed).
- **Likely location:** `CommandLine/Cli/Curl.Cli.UnitLibrary/CommandLineOptionTable.cs`: the `-J` (`remote-header-name`) handler should also set `SuppressConnectHeaders`, as 8.23.0's getparam does.
- **Acceptance check:** (a) and (b) create `cd.txt` and exit 0; (c) `hd.txt` has no CONNECT lines.

### STD-290: Windows: `--create-dirs` cannot create directories when the full path is longer than 260 characters

- **Severity:** Medium · **Confidence:** Confirmed (2 runs) · **Area:** output files; a curl 8.23.0 change ("add Unicode and long-filename support to --create-dir")
- **Repro:** from a directory about 90 characters deep: `curl -sS --create-dirs -o "<100×a>/<107×b>/<68×c>/f.txt" http://127.0.0.1:P/anything/x` (full path ~368 characters).
- **Expected (REF1 8.23.0):** creates the tree and the file, exit 0.
- **Actual (.NET Windows):** `curl: Error creating directory aaaa…/bbbb…` then `curl: (23) Failed writing received data to disk/application`. With the directories already present the port writes the file. Git curl 8.22.0 also fails (an 8.23.0 change missed).
- **Likely location:** the `--create-dirs` directory creation in `Hosts/Curl/Curl.Console` (`DeferredOutputFileStream.cs` or the physical file-system helper): create with `\\?\`-prefixed or long-path-aware calls.
- **Acceptance check:** the repro exits 0 and the file exists.

### STD-253 (NOT FIXED): TLS 1.3 server that requires or refuses a client certificate: the exit-56 text differs from curl

- **Severity:** Low · **Confidence:** Confirmed (3+ runs each) · **Area:** HTTPS client-certificate refusal text, Windows build
- **Servers:** (a) a Python `ssl` server on `127.0.0.1:39060`: `PROTOCOL_TLS_SERVER`, TLS 1.3, `verify_mode=CERT_REQUIRED`, `load_verify_locations(root.pem)`, certificate = a leaf issued by a self-signed `root.pem`, SAN `localhost, 127.0.0.1, ::1`; (b) ghostunnel (Go TLS 1.3): set up a CA with the review workspace's `sh docker/step-ca/setup.sh r1-stepca 39070 <dir>/ca`, then `docker run -d --name r1-gt-mtls --network r1-net -v "<dir>/ca:/certs:ro" -p 127.0.0.1:39074:8443 ghostunnel/ghostunnel:v1.11.5-alpine server --listen 0.0.0.0:8443 --target echo:8080 --unsafe-target --cert /certs/good-full.crt --key /certs/good.key --cacert /certs/root_ca.crt --allow-cn alice` (backend `mendhak/http-https-echo:43`, alias `echo`).
- **Repro / expected (REF1 8.23.0) / actual (.NET), all exit 56:**
  1. `curl -sS --ssl-no-revoke --cacert root.pem --ssl-auto-client-cert https://localhost:39060/` — REF1 `curl: (56) Recv failure: Connection was aborted`; port `curl: (56) Failure when receiving data from the peer`.
  2. `curl -sS --ssl-no-revoke --cacert ca/root_ca.crt https://localhost:39074/x` — REF1 (and Git curl 8.22) `curl: (56) schannel: failed to read data from server: SEC_E_ILLEGAL_MESSAGE (0x80090326) - This error usually occurs when a fatal SSL/TLS alert is received (e.g. handshake failed). More detail may be available in the Windows System event log.`; port `curl: (56) Recv failure: Connection was aborted`.
  3. `curl -sS -m 5 -x https://localhost:39074 --proxy-insecure --proxy-ssl-auto-client-cert http://example.invalid/x` — REF1 the SEC_E_ILLEGAL_MESSAGE text of case 2; port `curl: (56) Failure when receiving data from the peer`.
  The previous report's repro (server a, no `--ssl-auto-client-cert`) now matches.
- **Cause:** curl's text follows what the socket delivered (Go sends the alert then FIN, Schannel decrypts the alert → SEC_E_ILLEGAL_MESSAGE; Python resets → "Connection was aborted"). The port picks the text from `peerVerified` / whether a certificate was presented (BL-6213 / BL-6251 heuristics).
- **Likely location:** `Transfer/Networking/Curl.Networking.UnitLibrary/TlsFailureMessages.cs`, `AlertReadFailure` / `SchannelHandBuiltAlertReadFailure`: derive the text from the actual read outcome (alert record decrypted versus WSAECONNABORTED / reset).
- **Acceptance check:** repro 1 prints `curl: (56) Recv failure: Connection was aborted`; repros 2 and 3 print the `schannel: failed to read data from server: SEC_E_ILLEGAL_MESSAGE (0x80090326) …` text; all exit 56.

### STD-279: Windows LDAP without `-u`: "Timeout" where curl says "Invalid Credentials" when the server offers GSSAPI beside other SASL mechanisms

- **Severity:** Low · **Confidence:** Confirmed (2 runs each, mock and OpenDJ) · **Area:** LDAP bind error text, Windows build
- **Servers:** a minimal LDAPv3 mock whose rootDSE offers `GSSAPI,PLAIN,DIGEST-MD5` and logs every bind (`python -I ldapmock.py 39251 "GSSAPI,PLAIN,DIGEST-MD5" mock.log`); OpenDJ: `docker run -d --name x-opendj -e ROOT_PASSWORD=password -e ADD_BASE_ENTRY=--addBaseEntry -e SAMPLE_DATA=250 -v "<review repo>\docker\opendj\data:/opt/opendj/bootstrap/data:ro" -p 127.0.0.1:39227:1389 openidentityplatform/opendj:5.2.0`
- **Repro:** `curl -sS "ldap://127.0.0.1:39251/dc=mock??base"` and `curl -sS "ldap://127.0.0.1:39227/dc=example,dc=com?ou?one"`
- **Expected (REF1 `C:\Windows\System32\curl.exe` 8.23.0; REF2 8.22.0 agrees):** `curl: (38) LDAP local: bind via ldap_win_bind Invalid Credentials`, exit 38 (on the mock: 4 rootDSE reads per attempt, no bind sent).
- **Actual (.NET Windows):** `curl: (38) LDAP local: bind via ldap_win_bind Timeout`, exit 38 (3 rootDSE reads, no bind). No credentials are sent; only the error text differs.
- **Likely location:** `Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitLibrary/WinLdapLogonBind.cs`, `BindWithOfferedMechanismAsync` (its comment chooses "no bind at all (`Timeout`) when `GSSAPI` is offered beside others").
- **Acceptance check:** both repros print `curl: (38) LDAP local: bind via ldap_win_bind Invalid Credentials`.

### STD-280: Windows LDAP `--negotiate`: the port binds with SASL DIGEST-MD5 when the server does not offer GSS-SPNEGO, where curl binds with GSSAPI or Sicily NTLM

- **Severity:** Low · **Confidence:** Confirmed (3 servers, 2 runs each) · **Area:** LDAP bind mechanism, Windows build
- **Servers:** the LDAP mock offering `GSSAPI` only (`python -I ldapmock.py 39250 GSSAPI mock.log`) or `PLAIN` only (`ldapmock.py 39252 PLAIN mock.log`); `docker run -d --name x-openldap26 -p 127.0.0.1:39220:389 curlreview/openldap26:1` (built from the review workspace's `docker/openldap26`).
- **Repro:** `curl -sS --negotiate -u : "ldap://127.0.0.1:39250/dc=mock??base"` (also with `-u bob:secret`, and on port 39252), and `curl -sS --negotiate -u : "ldap://127.0.0.1:39220/dc=example,dc=org??base"`
- **Expected (REF1 8.23.0 and REF2 8.22.0, WinLDAP `LDAP_AUTH_NEGOTIATE`):** GSSAPI-only mock: two SASL `GSSAPI` binds (tag `0xa3`); PLAIN-only mock: a Sicily NTLM bind (`0x8a` then `0x8b`), twice; OpenLDAP 2.6: `curl: (38) LDAP local: bind via ldap_win_bind Invalid DN Syntax`.
- **Actual (.NET Windows):** on both mocks one SASL bind with mechanism `DIGEST-MD5` and no credentials (exit 38, same text as the reference); OpenLDAP 2.6: `curl: (38) LDAP local: bind via ldap_win_bind Authentication Method Not Supported`. Samba AD (offers GSS-SPNEGO) works as the reference does; a non-AD Kerberos directory (e.g. FreeIPA, GSSAPI only) would get DIGEST-MD5 instead of a Kerberos bind.
- **Likely location:** `Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitLibrary/LdapAuthenticatedBind.cs`, `NegotiateAsync` (falls back to `DigestAsync` when `offersSpnego` is false; comment cites BL-5314).
- **Acceptance check:** the GSSAPI-only mock log shows two `tag=0xa3 mech=GSSAPI` binds from the port and no `DIGEST-MD5`; the OpenLDAP 2.6 repro prints `bind via ldap_win_bind Invalid DN Syntax`.

### STD-281: Windows `ldaps://` with `--cacert`: exit 60 with Schannel's raw text where curl gives exit 38 "Server Down" (matching CA) or its own exit-60 text (non-matching CA)

- **Severity:** Low · **Confidence:** Confirmed (2 runs; REF1 and REF2 agree) · **Area:** LDAPS trust error reporting, Windows build
- **Servers:** glauth with a self-signed `cert.pem` (SAN localhost, 127.0.0.1): `docker run -d --name x-glauth -v <review repo>/docker/glauth/config.cfg:/app/config/config.cfg:ro -v <certdir>:/app/tls:ro -p 127.0.0.1:39223:3894 glauth/glauth:v2.5.5`; openldap26 with ldaps on `127.0.0.1:39221`.
- **Repro:** `curl -sS --cacert cert.pem -u "cn=serviceuser,ou=svcaccts,dc=glauth,dc=com:mysecret" "ldaps://127.0.0.1:39223/dc=glauth,dc=com?mail?sub?(cn=johndoe)"` (`cert.pem` is the server's own certificate) and `curl -sS --cacert cert.pem -u ":" "ldaps://127.0.0.1:39221/dc=example,dc=org??base"` (a CA that does not match).
- **Expected (REF1 8.23.0):** matching CA: `curl: (38) LDAP local: bind via ldap_win_bind Server Down`, exit 38 (curl's own `--cacert` check passes, then WinLDAP's connection rejects the certificate); non-matching CA: `curl: (60) schannel: the certificate or certificate chain is based on an untrusted root`.
- **Actual (.NET Windows):** both: `curl: (60) schannel: SEC_E_UNTRUSTED_ROOT (0x80090325) - The certificate chain was issued by an authority that is not trusted.`, exit 60. Without `--cacert` the port matches REF1.
- **Likely location:** `Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitLibrary/LdapProtocolHandler.cs`, `WinLdapTargetOf` / `WinLdapConnectFailure` (curl's first, `--cacert`-aware check is not reproduced before WinLDAP's own handshake).
- **Acceptance check:** the first repro prints `curl: (38) LDAP local: bind via ldap_win_bind Server Down` (exit 38); the second prints `curl: (60) schannel: the certificate or certificate chain is based on an untrusted root`.

### STD-283: legacy TLS: a server that only speaks a lower TLS version answers with a protocol_version alert, and the port prints a different exit-35 text

- **Severity:** Low · **Confidence:** Confirmed (2 runs) · **Area:** TLS version negotiation errors, Windows build
- **Server:** `curlreview/openssl-tls:1` from the review workspace's `docker/openssl-tls` (README has the full run command): `docker run -d --name r1-ossl -e OCSP_URL=http://127.0.0.1:39115 -p 127.0.0.1:39110:4410 … curlreview/openssl-tls:1`; port 39110 is TLS 1.0 only. CA: `docker cp r1-ossl:/pki/ca.crt ossl-ca.crt`.
- **Repro:** `curl -sS --cacert ossl-ca.crt --tlsv1.1 --tls-max 1.1 https://localhost:39110/hello.txt` and `curl -sS --cacert ossl-ca.crt --tlsv1.1 --tls-max 1.2 https://localhost:39110/hello.txt`
- **Expected (REF1 8.23.0), both:** `curl: (35) schannel: next InitializeSecurityContext failed: SEC_E_ALGORITHM_MISMATCH (0x80090331) - The client and server cannot communicate, because they do not possess a common algorithm.`, exit 35.
- **Actual (.NET Windows), exit 35:** first: `curl: (35) schannel: failed to receive handshake, SSL/TLS connection failed`; second: `curl: (35) schannel: next InitializeSecurityContext failed: SEC_E_ILLEGAL_MESSAGE (0x80090326) - This error usually occurs …`. All other TLS 1.0/1.1/1.2 combinations on ports 39110–39112 match.
- **Likely location:** `Transfer/Networking/Curl.Networking.UnitLibrary/TlsFailureMessages.cs`, `SchannelSslConnectError`: the `offersOnlyVersionsBelowTls12` branch and the SEC_E_ILLEGAL_MESSAGE mapping apply where Schannel reports SEC_E_ALGORITHM_MISMATCH (server alert 70, protocol_version).
- **Acceptance check:** both repros print the SEC_E_ALGORITHM_MISMATCH line above and exit 35.

### STD-284: `-v` with the default revocation check omits "added N certificate(s) from CA file" and "reusing certificate store from cache"

- **Severity:** Low · **Confidence:** Confirmed (4 servers, 2 runs each) · **Area:** `-v` TLS diagnostics, Windows build
- **Repro:** `curl -sv --cacert ossl-ca.crt https://localhost:39112/hello.txt -o out.tmp 2>&1 | findstr schannel` (server: `curlreview/openssl-tls:1` from the review workspace's `docker/openssl-tls`, run as its README says with the TLS 1.2 listener published on `127.0.0.1:39112`; CA from `docker cp <container>:/pki/ca.crt ossl-ca.crt`); same for any `--cacert` run with revocation checking on, e.g. step-ca `--cacert ca/intermediate_ca.crt https://localhost:39073/x`, or with `--ssl-revoke-best-effort`.
- **Expected (REF1 8.23.0):** `* schannel: added 1 certificate(s) from CA file 'ossl-ca.crt'`, `* schannel: connection hostname (localhost) validated against certificate name (localhost)`, and for each TLS 1.3 ticket `* schannel: reusing certificate store from cache` plus the validated line again.
- **Actual (.NET Windows):** only the single "validated" line. With `--ssl-no-revoke` the port prints all lines, identical to REF1.
- **Likely location:** `Transfer/Networking/Curl.Networking.UnitLibrary/SslStreamTlsProvider.cs`: `CaCertificateCount = CustomTrustCertificateCount(chainPolicy)` reads `chainPolicy?.CustomTrustStore.Count`, null/0 on the revocation-checking path; output in `CommandLine/Output/Curl.Output.UnitLibrary/SchannelVerificationText.cs` and `SchannelRenegotiationText.cs`.
- **Acceptance check:** the repro without `--ssl-no-revoke` shows `* schannel: added 1 certificate(s) from CA file 'ossl-ca.crt'` and `* schannel: reusing certificate store from cache`, as REF1 does.

### STD-285: `-v` omits curl's echo of the exit-60 failure text before "closing connection"

- **Severity:** Low · **Confidence:** Confirmed (5 cases) · **Area:** `-v` TLS diagnostics, Windows build
- **Repro:** `curl -sv --cacert ca/root_ca.crt https://localhost:39072/x` (a step-ca-revoked certificate behind ghostunnel; the review workspace's `docker/step-ca/README.md` gives the setup, ports 39070–39073). The same for "the revocation status is unknown", `schannel: error 0x00008000` (name constraint), "the certificate or certificate chain is based on an untrusted root" (`--cacert` with the wrong anchor) and "the certificate chain is incomplete".
- **Expected (REF1 8.23.0):** `* schannel: trust for this certificate or one of the certificates in the certificate chain has been revoked` (the failf text), then `* closing connection #0`.
- **Actual (.NET Windows):** only `* closing connection #0`.
- **Likely location:** `Transfer/Networking/Curl.Networking.UnitLibrary/SchannelFailureEcho.cs`, `IsEchoed`: echoes only exit-35 failures and `SchannelUntrustedRoot`, not the `--cacert` verification failures from `ServerCertificateVerification` (revoked, unknown, `error 0x…`, untrusted root, incomplete chain).
- **Acceptance check:** the repro's `-v` output has `* schannel: trust for this certificate or one of the certificates in the certificate chain has been revoked` immediately before `* closing connection #0`.

### STD-291: `--no-clobber` with a file name ending in "." numbers it as if it had an extension

- **Severity:** Low · **Confidence:** Confirmed (Windows and Linux) · **Area:** output files; curl 8.23.0's no-clobber naming
- **Repro:** Linux: `touch a.; curl -s --no-clobber -o a. http://127.0.0.1:P/uuid; ls -A`. Windows: run `curl -s --no-clobber -o x. http://127.0.0.1:P/uuid` twice (Windows drops the trailing dot of the first file).
- **Expected (curl 8.23.0: `i81b4u/byo-curl:8.23.0-2026120101` and REF1):** `a..1` (Linux) and `x..1` (Windows): in curl's `clobber_name` a dot with nothing after it means "no extension", so `.N` is appended.
- **Actual (.NET):** Linux `a-1.`; Windows `x-1`. `.hidden`, `noext`, `a.txt`, `arch.tar.gz` and `d.x/file` all match curl.
- **Likely location:** `Hosts/Curl/Curl.Console/NoClobberFileName.cs`: insert `-N` before the extension only when the dot is not the first character and something follows it.
- **Acceptance check:** the Linux repro lists `a..1`; Windows creates `x..1`.

### STD-292: `--no-clobber` tries one number more than curl 8.23.0

- **Severity:** Low · **Confidence:** Confirmed (2 runs) · **Area:** output files
- **Repro (Windows):** create `a.txt` and `a-1.txt` … `a-9998.txt`, then `curl -sS --no-clobber -o a.txt -w "%{filename_effective}" http://127.0.0.1:P/uuid`.
- **Expected (REF1 8.23.0):** `curl: (23) client returned ERROR on write of 53 bytes`, exit 23 (curl's loop `next_num < MAX_CLOBBER_ATTEMPTS (9999)` stops at 9998).
- **Actual (.NET):** writes `a-9999.txt`, exit 0. With 1–9997 present both write `a-9998.txt`.
- **Likely location:** `Hosts/Curl/Curl.Console/NoClobberFileName.cs`, `LastNumber = 9999` (should be 9998).
- **Acceptance check:** with `a-1.txt` … `a-9998.txt` present, the repro exits 23 and creates no `a-9999.txt`.

### STD-293: `--libcurl` does not re-set SSL verification for later `--next` handles

- **Severity:** Low · **Confidence:** Confirmed · **Area:** `--libcurl`
- **Repro:** `curl -sS -o NUL --libcurl lc.c http://127.0.0.1:P/get --next -o NUL http://127.0.0.1:P/get --next -o NUL http://127.0.0.1:P/get; grep -c "SSL_VERIFYPEER, 1L" lc.c` (also with `-H "X: 1"` or `-d x` in a later group).
- **Expected (REF1 8.23.0):** after every `curl_easy_reset(curl);` the code sets `CURLOPT_SSL_VERIFYPEER, 1L` and `CURLOPT_SSL_VERIFYHOST, 1L`: the count is 2.
- **Actual (.NET):** 0; the lines are emitted only when an earlier group used `-k`.
- **Likely location:** `CommandLine/Cli/Curl.Cli.UnitLibrary/LibcurlSourceCode.ProxyTlsAndAuthentication.cs` lines 187–188: the condition `options.Insecure || verificationRelaxedEarlier` must also hold for every handle after the first.
- **Acceptance check:** the repro's `grep -c` prints 2.

### STD-294: `%{url_effective}` after an absolute `Location` containing spaces keeps the raw spaces

- **Severity:** Low · **Confidence:** Confirmed · **Area:** redirects, write-out
- **Repro:** a mock answers `302` with `Location: http://127.0.0.1:P/echo?q=a b`: `curl -sS -L -o NUL -w "[%{url_effective}]" <mock>`; also `Location: http://127.0.0.1:P/echo#frag ment`.
- **Expected (REF1 8.23.0):** `[http://127.0.0.1:P/echo?q=a+b]` and `…/echo#frag%20ment`.
- **Actual (.NET):** `[http://127.0.0.1:P/echo?q=a b]` and `#frag ment`. The request line on the wire is right (`GET /echo?q=a+b`); a relative `Location` matches REF1.
- **Likely location:** `Transfer/Core/Curl.Core.UnitLibrary/RedirectFollower.cs`: the effective URL keeps the raw `Location` instead of the normalised URL.
- **Acceptance check:** the repro prints `?q=a+b` and `#frag%20ment`.

### STD-295: under `-Z`, a `--retry` wait holds back the other parallel transfers

- **Severity:** Low · **Confidence:** Confirmed (2 runs) · **Area:** `-Z` with `--retry`
- **Repro:** `curl -sS -Z --retry 1 --retry-delay 2 -o NUL -w "%{http_code}-%{num_retries} " http://127.0.0.1:P/status/503 -o NUL http://127.0.0.1:P/delay/1 -o NUL http://127.0.0.1:P/get` (go-httpbin)
- **Expected (REF1 8.23.0):** `200-0 200-0 503-1` in about 2.1 s (other transfers finish during the retry wait).
- **Actual (.NET):** `503-1 200-0 200-0` in about 3.1 s; `/delay/1` starts only after the 2-second retry wait.
- **Likely location:** the retry wait in `Hosts/Curl/Curl.Console/CurlCommandRunner.Retry.cs` and the parallel scheduler: the wait must not block other transfers.
- **Acceptance check:** the repro prints `200-0 200-0 503-1`.

### STD-296: HTTP/3: the port keeps uploading after the server has sent its final response; curl 8.23.0 stops

- **Severity:** Low · **Confidence:** Probable (behaviour Confirmed, 2 runs; Fedora curl 8.21 also sends everything) · **Area:** HTTP/3 upload
- **Server:** Caddy 2.11.9 HTTP/3 `file_server` on `127.0.0.1:39340` (a POST gets 405).
- **Repro:** `curl -sS -k --http3-only -o NUL -w "[%{exitcode} %{size_upload} %{http_code}]" --data-binary @big.bin https://localhost:39340/big.bin` (`big.bin` = 1,000,000 bytes), port run on the host, curl 8.23.0 from `i81b4u/byo-curl:8.23.0-2026120101`.
- **Expected (curl 8.23.0):** `[0 65370 405]` (stops sending, presumably on the server's STOP_SENDING).
- **Actual (.NET):** `[0 1000000 405]`. Over HTTP/2 both send everything.
- **Likely location:** `Wire/Quic/Curl.Quic.UnitLibrary` STOP_SENDING handling (RFC 9000 §3.5: stop sending and answer with RESET_STREAM).
- **Acceptance check:** `size_upload` is well under 1,000,000, exit 0.

### STD-297: SMTP `%{response_code}` is 000 after an AUTH refusal, or after a missing STARTTLS under `--ssl-reqd`; curl reports the last reply code

- **Severity:** Low · **Confidence:** Confirmed (Windows and Linux) · **Area:** SMTP write-out
- **Servers:** Exim: `docker run -d --name x-exim -p 127.0.0.1:39567:587 curlreview/exim:1` (user `test`/`test`; built from the review workspace's `docker/exim`; OpenSMTPD, docker-mailserver, James and mox behave the same). A Python mock on `127.0.0.1:39604` that sends `220 hi ESMTP`, answers EHLO with `250-hi` / `250 AUTH PLAIN LOGIN` (no STARTTLS) and everything else with `250 ok`.
- **Repro:**
  ```
  (a) curl -sS smtp://127.0.0.1:39567/c --ssl-reqd -k -u test:wrong --mail-from sender@test.local --mail-rcpt test@test.local -T mail.txt -w "[%{response_code}]"
      (also with --login-options AUTH=LOGIN or AUTH=CRAM-MD5, or over smtps://)
  (b) curl -sS --ssl-reqd --mail-from a@b --mail-rcpt c@d -T mail.txt smtp://127.0.0.1:39604/c -w "[%{response_code}]"
  ```
- **Expected:** (a) REF1 `C:\Windows\System32\curl.exe` 8.23.0 and WSL curl 8.18: `curl: (67) Login denied`, then `[535]`. (b) REF1 and Git curl 8.22: `curl: (64) …`, then `[250]` (the EHLO reply).
- **Actual (.NET, Windows and Linux):** same exit codes and stderr, but `[000]` in both. IMAP and POP3 login failures match the reference.
- **Likely location:** `Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpSaslAuthentication.cs`: `Finish` and `TryMechanismsAsync` return `TransferResult.Failure(CurlExitCode.LoginDenied, …)` without `Report.ResponseCode` (compare `SmtpSession.RefusedWithCode`, which sets it); the `--ssl-reqd` no-STARTTLS failure in `SmtpSession.SecureAsync` should carry the EHLO code.
- **Acceptance check:** (a) prints `[535]` and (b) prints `[250]`, exit codes unchanged, on Windows and Linux.

### STD-298: Windows TFTP to `localhost` when the server listens only on IPv4: the port falls back to 127.0.0.1 and succeeds while `-v` reports a connection to ::1; curl fails with exit 7

- **Severity:** Low · **Confidence:** Confirmed (Windows, 2+ runs) · **Area:** TFTP address fallback
- **Note:** the previous report recorded this as a deliberate port design (`PortUnreachableReportingDatagramChannel`) and did not file it. It is filed now because the port's `-v` output also misreports which address was used, and the port's target behaviour (curl 8.23.0) is exit 7.
- **Server:** any TFTP server bound only to `127.0.0.1:39607` serving `hello.txt` (a Python mock using `socket.bind(('127.0.0.1',39607))` is enough).
- **Repro:** `curl -sS tftp://localhost:39607/hello.txt -w "[%{size_download}|%{remote_ip}|%{exitcode}]\n"`, and the same with `-v -o /dev/null`.
- **Expected (REF1 8.23.0 and Git curl 8.22.0):** `curl: (7) Received too short packet`, `[0|::1|7]`; with `-v`: `Trying [::1]:39607...`, `Established connection to localhost (::1 port 39607)`, then repeated `* Received too short packet` (ICMP port unreachable), then failure.
- **Actual (.NET Windows):** prints `hello tftp`, `[11|127.0.0.1|0]`, exit 0; `-v` still says `Trying [::1]:39607...` and `Established connection to localhost (::1 port 39607)`, then OACK and data lines, with no line about moving to IPv4.
- **Likely location:** `Transfer/Networking/Curl.Networking.UnitLibrary/UdpDatagramConnector.cs` (per-address connect loop, around line 275) with `Original/Protocols/Tftp/Curl.Original.Protocol.Tftp.UnitLibrary/TftpDownload.cs` ("too short packet" handling): an ICMP unreachable on the first address is treated as a reason to try the next address.
- **Acceptance check:** the repro prints `curl: (7) Received too short packet` and `[0|::1|7]`, and `-v` shows the repeated `Received too short packet` lines and nothing from 127.0.0.1 — or, if the fallback stays by design, `-v` names 127.0.0.1 as the address used and an ADR records the difference.

### STD-299: FTP `--ftp-port` with a fixed port: after EPRT is refused the port reuses the same local port for PORT; curl re-binds and fails with "bind() failed, ran out of ports"

- **Severity:** Low · **Confidence:** Confirmed (Windows, 3 runs) · **Area:** FTP active mode
- **Server:** `docker run -d --name x-proftpd -e FTPUSER_PASS=secret -e PASV_MIN_PORT=39481 -e PASV_MAX_PORT=39488 -p 127.0.0.1:39480:21 -p 127.0.0.1:39481-39488:39481-39488 curlreview/proftpd:1` (built from the review workspace's `docker/proftpd`; through Docker NAT it answers EPRT and PORT with `500 Illegal … command`).
- **Repro:** `curl -sS -v --ftp-port 127.0.0.1:39621 ftp://127.0.0.1:39480/hello.txt -u ftpuser:secret`, and the range form `--ftp-port 127.0.0.1:39622-39625`.
- **Expected (REF1 8.23.0):** fixed port: `> EPRT |1|127.0.0.1|39621|`, `< 500 …`, `* disabling EPRT usage`, `* bind() failed, ran out of ports`, `curl: (30) bind() failed, ran out of ports`, and no PORT command. Range: PORT uses the next port (`PORT 127,0,0,1,154,199` = 39623).
- **Actual (.NET Windows):** fixed port: after `disabling EPRT usage` it sends `> PORT 127,0,0,1,154,197` (39621 again), gets 500 and ends `curl: (30) Failed to do PORT` (same exit code). Range: PORT reuses 39622 (`154,198`).
- **Likely location:** `Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary/FtpSession.cs`, `WarnEprtRefused` (around line 1843) and the PORT retry after it: curl closes the EPRT listener and binds again for PORT.
- **Acceptance check:** the fixed-port repro prints `curl: (30) bind() failed, ran out of ports` and sends no PORT; the range repro sends `PORT 127,0,0,1,154,199`.

### STD-269 (PARTLY FIXED): SFTP `%{time_pretransfer}` is taken at login, and an MQTT subscribe that ends by timeout has early pretransfer/starttransfer values

- **Severity:** Low · **Confidence:** Confirmed (2 runs per platform) · **Area:** SFTP and MQTT write-out timings
- **Now fixed:** SFTP/SCP failures (pretransfer = starttransfer = total), appconnect after a login failure, MQTT publish starttransfer = 0, MQTT retained-message starttransfer.
- **Servers:** `docker run -d --name x-sftp -p 127.0.0.1:39513:22 -v <review repo>/docker/atmoz-sftp/sftp.d:/etc/sftp.d:ro atmoz/sftp:alpine test:test:1001::upload` with `upload/up.bin` present; `eclipse-mosquitto:2.1.2-alpine` on `127.0.0.1:39528` (`listener 1883`, `allow_anonymous true`).
- **Repro:** `W="[%{exitcode}|ct=%{time_connect}|ac=%{time_appconnect}|pt=%{time_pretransfer}|st=%{time_starttransfer}|tt=%{time_total}]\n"`, then (a) `curl -s -k -o /dev/null -w "$W" sftp://test:test@127.0.0.1:39513/upload/up.bin`; (b) `curl -s -m 2 -o /dev/null -w "$W" mqtt://127.0.0.1:39528/none/x` (no retained message); (c) as (b) on `/ret/a` after `mosquitto_pub -r -t ret/a -m retained-A`.
- **Expected:** (a) Git curl 8.22.0 (REF1 has no SFTP) and WSL curl 8.18: `pt` after `ac`, after the SFTP subsystem init (e.g. `ac=0.049 pt=0.175 st=0.176`); (b) REF1 8.23.0: `pt` = `st` = total (`pt=2.011 st=2.011`); (c) REF1: `pt` ≈ total (2.01), `st=0.045`.
- **Actual (.NET):** (a) `pt` = `ac` (`ac=0.0599 pt=0.0599`), Windows and Linux; (b) `pt=0.0029 st=0.000000`; (c) `pt=0.0028` (just after CONNECT), `st` correct.
- **Likely location:** `Original/Protocols/Ssh/Curl.Original.Protocol.Ssh.UnitLibrary/SshProtocolHandler.cs`, `SshTransferClock` (`MarkTransferReady` stamped at login, should be after SFTP init/open); `Original/Protocols/Mqtt/Curl.Original.Protocol.Mqtt.UnitLibrary/MqttProtocolHandler.cs`, `StampTimings` (around line 244: a subscribe ending by timeout should stamp pretransfer, and starttransfer when nothing arrived, at completion).
- **Acceptance check:** (a) `pt` > `ac`; (b) `pt` = `st` ≈ `tt`; (c) `pt` ≈ `tt` and `st` ≈ 0.04.

### STD-271 (PARTLY FIXED): a failed IMAP fetch reports `%{time_starttransfer}` 0

- **Severity:** Low · **Confidence:** Confirmed (Windows 2 runs; Linux the same) · **Area:** IMAP write-out timings
- **Now fixed:** STARTTLS appconnect and pretransfer after login for IMAP, POP3 and SMTP.
- **Server:** `dovecot/dovecot:2.4.5` with `-e USER_PASSWORD=pass` and the review workspace's `docker/dovecot24/zz-curlreview.conf`, IMAP on `127.0.0.1:39570`.
- **Repro:** `curl -sS -u alice:pass "imap://127.0.0.1:39570/INBOX/;UID=99" -o /dev/null -w "pre=%{time_pretransfer} start=%{time_starttransfer} [%{exitcode}]\n"`
- **Expected (REF1 8.23.0):** `pre=0.0141 start=0.0141 [78]` (start equals pre).
- **Actual (.NET):** `pre=0.0167 start=0.000000 [78]`.
- **Likely location:** `StampTimings` in `Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitLibrary/ImapProtocolHandler.cs`: on failure set starttransfer to the pretransfer stamp.
- **Acceptance check:** the repro prints `start` equal to `pre`, not 0.

## Part B — .NET extended protocols and extension options

Judged against the port's own documentation, help text and the protocols' specifications, never against C curl. Ordered by severity.

### EXT-141: smb ignores `-C` and `-r`: a resume appends the whole file to the partial file, and a range returns the whole file, both with exit 0

- **Severity:** Medium · **Confidence:** Confirmed (2 runs Windows, 1 run Linux port) · **Area:** extended protocol `smb` (moved from Part A by ADR-1528)
- **Server:** `docker run -d --name x-samba -p 127.0.0.1:39641:445 -e ACCOUNT_alice=alice -e UID_alice=1000 -e SAMBA_GLOBAL_CONFIG_server_SPACE_min_SPACE_protocol=NT1 -e SAMBA_GLOBAL_CONFIG_ntlm_SPACE_auth=yes -e 'SAMBA_VOLUME_CONFIG_share=[share]; path=/shares/share; valid users = alice; guest ok = no; read only = no; browseable = yes' servercontainers/samba:smbd-only-a3.24.1-s4.23.8-r0`, then `docker exec x-samba sh -c 'mkdir -p /shares/share; chown -R alice /shares/share'`.
- **Repro:**
  ```
  head -c 300000 /dev/urandom > big.bin
  curl -sS -u alice:alice -T big.bin smb://127.0.0.1:39641/share/big.bin
  head -c 299990 big.bin > resume.bin
  curl -sS -u alice:alice -C - smb://127.0.0.1:39641/share/big.bin -o resume.bin -w "%{size_download}\n"; wc -c resume.bin; cmp resume.bin big.bin
  curl -sS -u alice:alice -r 100-109 smb://127.0.0.1:39641/share/big.bin -o r.out -w "%{size_download}\n"; wc -c r.out
  ```
- **Expected (port's own docs and its other storage schemes):** Protocols.md says smb "Downloads and uploads a file". The port's other storage schemes either honour `-r`/`-C` (s3 and gs send `Range`; s3 `-C -` resumes correctly) or refuse them before any request with exit 4 (oci, az: "transfers only whole manifests and blobs, so -r and -C ... fail with exit 4"). smb must do one of these: read from the offset (SMB_COM_READ_ANDX offset), or exit 4 without touching the output file.
- **Actual (.NET, Windows and Linux):** `-C -` prints `300000`, exit 0; `resume.bin` becomes 599990 bytes (the whole file appended after the partial one; `cmp` differs at byte 299991). `-r 100-109` writes all 300000 bytes, exit 0.
- **Likely location:** `Extended/Protocols/Smb/Curl.Extended.Protocol.Smb.UnitLibrary/SmbFileTransfer.cs` and `SmbReadRequest.cs` (read offset always starts at 0); `SmbProtocolHandler.cs` (no refusal like `OciByteRangeRefusal` / `GcsByteRangeRefusal`).
- **Acceptance check:** after the `-C -` command, `resume.bin` is 300000 bytes, `cmp resume.bin big.bin` prints nothing and `%{size_download}` is 10 — or the command exits 4 and `resume.bin` stays 299990 bytes. `-r 100-109` writes exactly 10 bytes equal to bytes 100–109 of `big.bin`, or exits 4.

### EXT-146: `--cache-dir` keeps serving a stored GET after a POST, PUT or DELETE to the same URL

- **Severity:** Medium · **Confidence:** Confirmed (Windows 2 runs, Linux 1) · **Area:** extension option `--cache-dir`
- **Mock:** a Python HTTP server on `127.0.0.1:39870` that answers every method with 200, `Cache-Control: max-age=60` and the body `n=<request counter> m=<method>`.
- **Repro:**
  ```
  curl -s --cache-dir cdw http://127.0.0.1:39870/p2
  curl -s --cache-dir cdw -X PUT -d new http://127.0.0.1:39870/p2
  curl -s --cache-dir cdw -X DELETE http://127.0.0.1:39870/p2
  curl -s --cache-dir cdw http://127.0.0.1:39870/p2
  ```
- **Expected (the option's help names RFC 9111):** RFC 9111 §4.4: a cache must invalidate the target URI after an unsafe method receives a non-error status, so the last GET goes to the server.
- **Actual (.NET):** the last GET prints the first response again (`n=16 … m=GET`), the server logs no GET, exit 0. `-d x` (POST) behaves the same.
- **Likely location:** `Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitLibrary/HttpCacheTransferHook.cs` and `CacheableRequest.cs`: only plain GET transfers are hooked, so unsafe methods never remove the `CacheKey` entry (nor the `Location` / `Content-Location` entries).
- **Acceptance check:** the server logs a fourth request `GET /p2` and the last command prints a new `n=` value.

### EXT-147: `--cache-dir` serves a response fetched with one user's `-u` credentials to a request with other, wrong or no credentials

- **Severity:** Medium (credential boundary: another identity's authenticated response is served without the origin checking the credentials) · **Confidence:** Confirmed (Windows 2 runs, Linux 1) · **Area:** extension option `--cache-dir`
- **Mock:** a Python HTTP server on `127.0.0.1:39870` that answers every method with 200, `Cache-Control: max-age=60` and the body `n=<request counter> auth=<Authorization header received>`.
- **Repro:**
  ```
  curl -s --cache-dir cdw -u alice:pa http://127.0.0.1:39870/a2 -w "[%{http_code} %{exitcode}]\n"
  curl -s --cache-dir cdw -u bob:WRONG http://127.0.0.1:39870/a2 -w "[%{http_code} %{exitcode}]\n"
  curl -s --cache-dir cdw http://127.0.0.1:39870/a2
  ```
- **Expected:** a request with different or wrong credentials does not get another identity's authenticated response without revalidation: key stored entries on the credential, or do not reuse an entry stored for a request with `Authorization` for a request whose `Authorization` differs (RFC 9111 §3.5 intent). `ResponseStorability` treats the cache as private, but one `--cache-dir` is commonly shared by scripts using different accounts.
- **Actual (.NET):** bob with a wrong password gets `n=15 auth=Basic YWxpY2U6cGE=` (alice's response), `[200 0]`; the unauthenticated request gets the same; the server sees only alice's request.
- **Likely location:** `Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitLibrary/CacheKey.cs` (key = method + URI only), `ResponseStorability.cs` (`isSharedCache: false`), `HttpCacheTransferHook.IsFreshFor`.
- **Acceptance check:** the second and third commands reach the server (it logs `Auth=Basic Ym9iOldST05H`, then `Auth=None`), and bob gets the server's answer, not alice's.

### EXT-148: Windows: `--webdav-sync` writes remote names ending in a dot or a space onto a different local file, and creates device-name files such as `CON`

- **Severity:** Medium (silent wrong file content) · **Confidence:** Confirmed (2 runs) · **Area:** extension option `--webdav-sync`, Windows build
- **Mock:** a Python WebDAV server on `127.0.0.1:39852`: `PROPFIND /c/` returns a 207 listing `/c/x.txt`, `/c/x.txt.` and `/c/y.txt%20` (each with `getcontentlength` and `getlastmodified`); `GET` returns the request path as the body. A second listing names `/d/CON` and `/d/aux.txt`.
- **Repro:** `curl -sS --webdav-sync c http://127.0.0.1:39852/c/`, then `cat c/x.txt`, then run the sync again; also sync `/d/`.
- **Expected (the port's own rule in `WebDavSyncPlanner`):** names Windows cannot hold are refused "on every platform" so nothing lands in the wrong place: names ending in `.` or space and reserved device names are reported `refused`.
- **Actual (.NET Windows):** first sync prints `downloaded c\x.txt`, `downloaded c\x.txt.`, `downloaded c\y.txt `, exit 0; `c/x.txt` then holds `/c/x.txt.` (the server's `x.txt` overwritten by `x.txt.`) and `y.txt ` became `y.txt`; the second run prints `current c\x.txt.` and `downloaded c\x.txt`, so the two keep overwriting each other. A real file named `CON` is created (PowerShell `Remove-Item` and `rd` cannot delete it; Git Bash `rm -rf` can).
- **Likely location:** `Extended/Features/WebDavTools/Curl.Extension.WebDavTools.UnitLibrary/Sync/WebDavSyncPlanner.cs` (`WebDavSyncRefusalKind` checks).
- **Acceptance check:** the repro prints `refused` for `/c/x.txt.`, `/c/y.txt%20`, `/d/CON` and `/d/aux.txt`, and `c/x.txt` contains `/c/x.txt`.

### EXT-149: `--odoh-proxy` / `--odoh-target` connections ignore `--resolve`, `--connect-to`, `--cacert` and `-k`, and every failure is reported only as "Could not resolve host"

- **Severity:** Medium · **Confidence:** Confirmed (3+ runs) · **Area:** extension options `--odoh-proxy`, `--odoh-target`
- **Servers:** an HTTP logger on `127.0.0.1:39802` that answers 200 to any path; the review workspace's `docker/modoh` stack (relay and target behind Caddy TLS with a test CA, published on `127.0.0.1:39947`).
- **Repro:**
  ```
  curl -sS -m 5 --resolve odoh-target.test:39802:127.0.0.1 --odoh-target http://odoh-target.test:39802/dns-query --odoh-proxy http://127.0.0.1:39801/proxy http://www.example.test:39802/
  curl -sS -m 5 --resolve odoh-target.test:39947:127.0.0.1 --resolve odoh-relay.test:39947:127.0.0.1 --cacert ca.pem --ssl-no-revoke --odoh-target https://odoh-target.test:39947/dns-query --odoh-proxy https://odoh-relay.test:39947/proxy http://www.example.test/
  (the same with -k instead of --cacert)
  control: --odoh-target http://127.0.0.1:39802/dns-query reaches the logger (GET /.well-known/odohconfigs)
  ```
- **Expected (port docs):** proxy and target names are resolved "with curl's resolver", so `--resolve` / `--connect-to` apply; TLS to them honours curl's trust options (as `--doh-url` does with `--doh-insecure` and the CA options) or the docs say otherwise; a failure to reach or verify the proxy or target is reported as such (e.g. "ODoH target … certificate not trusted").
- **Actual (.NET):** the logger sees no request; the modoh relay and Caddy see nothing; every case ends `curl: (6) Could not resolve host: www.example.test`; `-v` says nothing about ODoH. ODoH is unusable with a private CA or a pinned address and cannot be diagnosed.
- **Likely location:** `Extended/Features/ObliviousDoh/Curl.Extension.ObliviousDoh.UnitLibrary/ObliviousDohResolverHook.cs` (builds `new SslStreamTlsProvider(new TlsClientOptions(), …)` and a `TcpConnector` over the bare resolver); `ObliviousDohResolver` ("Any failure gives no addresses").
- **Acceptance check:** the first repro logs `GET /.well-known/odohconfigs` on `127.0.0.1:39802`; the modoh repro resolves `www.example.test` to `192.0.2.53` (`-v` shows `Trying 192.0.2.53`); an unreachable proxy gives an error that names the ODoH proxy.

### EXT-150: with `--masque`, HTTP/3 transfers resolve the target name locally and send the proxy an IP address (TFTP sends the name)

- **Severity:** Medium (the local resolver sees every visited host name, defeating the privacy proxy) · **Confidence:** Confirmed (2 runs) · **Area:** extension option `--masque` (CONNECT-UDP)
- **Mock:** a TCP listener on `127.0.0.1:39944` that logs the first bytes it receives (the MASQUE upgrade request).
- **Repro:**
  ```
  curl -sS -k -m 5 --masque "http://127.0.0.1:39944/masque?h={target_host}&p={target_port}" --http3-only https://localhost:39943/
  curl -sS -k -m 5 --masque "http://127.0.0.1:39944/masque?h={target_host}&p={target_port}" tftp://localhost:39943/file
  curl -v -k -m 5 --masque "http://127.0.0.1:39944/masque?h={target_host}&p={target_port}" --http3-only https://example.invalid.r6test/
  ```
- **Expected:** the help says UDP is proxied "so QUIC and HTTP/3 run through it"; RFC 9298 allows `target_host` to be a DNS name the proxy resolves, and the port's TFTP path already sends the name. HTTP/3 should send the name and not resolve it locally.
- **Actual (.NET):** HTTP/3 sends `GET …?h=%3A%3A1&p=39943` then `?h=127.0.0.1&p=39943` (it resolved `localhost` itself); a name that does not resolve locally fails with `curl: (6) Could not resolve host` before the proxy is contacted; TFTP sends `?h=localhost`.
- **Likely location:** `Extended/Features/Masque/Curl.Extension.Masque.UnitLibrary/Tunnel/MasqueDatagramConnector.cs` and `MasqueConnectionHook.cs` (the QUIC path hands over an already-resolved endpoint).
- **Acceptance check:** the first repro logs `?h=localhost&p=39943`, and the `.invalid` repro reaches the proxy listener instead of exiting 6.

### EXT-142: redis exits 8, not 67, when the server accepts `HELLO 3` and then answers the command with `NOAUTH`

- **Severity:** Low · **Confidence:** Confirmed (2 runs) · **Area:** extended protocol `redis`, authentication
- **Server:** `docker run -d --name x-kvrocks -p 127.0.0.1:39653:6666 apache/kvrocks:2.17.0 --requirepass smokepw`
- **Repro:** `curl -sS redis://127.0.0.1:39653/PING; echo rc=$?`
- **Expected (port's own rule):** a refused login exits 67 — the redis library states "NOAUTH or WRONGPASS ... end with exit 67" (`RedisClientFlow`, conformance case Redis:HELLO-4). valkey 9.2, redis 8.8.4 and dragonfly 2.1 answer HELLO with NOAUTH and the port already exits 67 there. NOAUTH on the command itself is the same condition.
- **Actual (.NET):** `curl: (8) Redis server answered PING with error: NOAUTH Authentication required.`, exit 8.
- **Likely location:** `Extended/Protocols/Redis/Curl.Extended.Protocol.Redis.UnitLibrary/Client/RedisClientFlow.cs` (the NOAUTH/WRONGPASS check covers only the HELLO reply, around line 67).
- **Acceptance check:** the repro prints `curl: (67) …NOAUTH…` and `rc=67`.

### EXT-143: amqp (0-9-1) exits 8, not 67, on a wrong password when the broker closes with reply code 530

- **Severity:** Low · **Confidence:** Confirmed (2 runs) · **Area:** extended protocol `amqp`, authentication
- **Server:** `docker run -d --name x-qpid -p 127.0.0.1:39682:5672 apache/qpid-broker-j:10.1.1-alpine` (valid user admin/admin)
- **Repro:** `curl -sS -u admin:bad -d x amqp://127.0.0.1:39682/%2F/q91; echo rc=$?`
- **Expected:** exit 67 (login denied), as the port already gives for LavinMQ's 403 and for wrong passwords on stomp, amqp1, nats, mqtt5 and xmpp. Any `connection.close` that arrives after `connection.start-ok` and before `connection.open-ok` is a refused login, whatever its reply code.
- **Actual (.NET):** `curl: (8) AMQP server sent connection.close: reply code 530, Authentication failed`, exit 8.
- **Likely location:** `Extended/Protocols/Amqp0/Curl.Extended.Protocol.Amqp0.UnitLibrary/Client/Amqp0ClientFlow.cs`, line 244 (`replyCode == AccessRefused ? LoginDenied : WeirdServerReply`).
- **Acceptance check:** the repro exits 67; a missing vhost after a good login (404) still exits 8.

### EXT-144: `Documentation/Protocols.md` is stale after the folder move and the 8.23.0 retarget: all 74 library links are broken and it still names curl 8.22.0 as the target

- **Severity:** Low · **Confidence:** Confirmed · **Area:** documentation of extended and original protocols
- **Repro (in a clone at the reviewed commit):**
  ```
  cd Documentation
  for l in $(grep -o '](\.\./Curl[^)]*)' Protocols.md | sed 's/](//;s/)$//'); do [ -e "$l" ] || echo BROKEN $l; done | wc -l
  grep -n "8.22.0" Protocols.md
  ```
- **Expected:** every link resolves (ADR-1540 moved e.g. `Curl.Extended.Protocol.Smb.UnitLibrary` to `Extended/Protocols/Smb/Curl.Extended.Protocol.Smb.UnitLibrary`); the intro names the current target 8.23.0 (ADR-1528, `Gap/Baselines/target.json`); the SMB row links a conformance matrix like the other extended protocols.
- **Actual:** the loop prints 74 (all links broken); line 5 says original protocols "behave like upstream curl 8.22.0 (the targeted version…)"; `Documentation/Conformance/Extended/` has `CurlSurface-Transfer-Smb.md` but no `Smb.md` matrix.
- **Likely location:** `Documentation/Protocols.md`, `Documentation/Conformance/Extended/`.
- **Acceptance check:** the loop prints 0, and `grep -c "8.22.0" Documentation/Protocols.md` is 0 (or 8.22.0 appears only as history).

### EXT-145: `--proto` and `--proto-redir` cannot name any extended scheme, so one extended protocol cannot be allowed alone or denied

- **Severity:** Low · **Confidence:** Confirmed · **Area:** `--proto` / `--proto-redir` with extended protocols
- **Repro:**
  ```
  curl --proto =s3 s3://b/k            (same for redis, kafka, dns, mqtt5, oci, gs, az, smb)
  curl --proto -smb -u alice:alice smb://127.0.0.1:39641/share/x
  curl --proto =https smb://127.0.0.1:39641/share/x
  ```
- **Expected:** with `CURL_EXTENSIONS=0`, exit 2 is right (ADR-1528). With extensions on, the port should let `--proto` name its own schemes (allow only smb, or deny smb NTLM logins while keeping others), or document that it cannot.
- **Actual (.NET):** the first two print `curl: unrecognized protocol 's3'` / `'smb'` and `option --proto: is badly used here`, exit 2. The third does refuse smb (`Protocol "smb" is disabled`, exit 1), so only the deny-all route works.
- **Likely location:** `CommandLine/Cli/Curl.Cli.UnitLibrary/CommandLineProtocolSet.cs` (known-scheme list).
- **Acceptance check:** with extensions on, `curl --proto =smb -u alice:alice smb://127.0.0.1:39641/share/hello.txt` downloads, and `curl --proto -smb smb://…` exits 1 with `Protocol "smb" is disabled` — or the help text and docs state the limit.

### EXT-151: `--masque` with HTTP/3: a proxy that refuses or closes is reported as exit 56 "QUIC: recvfrom() … Connection refused", and `-v` shows a connection to the target

- **Severity:** Low · **Confidence:** Confirmed (3 runs) · **Area:** extension option `--masque`
- **Mock:** a TCP listener on `127.0.0.1:39944` that logs the first bytes it receives and closes without answering.
- **Repro:** `curl -v -k -m 5 --masque "http://127.0.0.1:39944/masque?h={target_host}&p={target_port}" --http3-only https://127.0.0.1:39943/`
- **Expected (port docs, `MasqueDatagramConnector`):** every open failure other than an unreachable proxy is exit 7; TFTP gives `curl: (7) MASQUE proxy closed the connection before answering the connect-udp upgrade`.
- **Actual (.NET):** `* Trying 127.0.0.1:39943...` (the target, not the proxy), then `curl: (56) QUIC: recvfrom() unexpectedly returned -1 (errno=10061; Connection refused)`; the listener shows the upgrade request did reach the proxy.
- **Likely location:** `Extended/Features/Masque/Curl.Extension.Masque.UnitLibrary/Tunnel/MasqueDatagramConnector.cs` and `MasqueConnectionHook.cs`; the QUIC transport's error mapping over `ConnectUdpChannel`.
- **Acceptance check:** the repro exits 7 with the same "MASQUE proxy closed…" message TFTP gives, and `-v` names the proxy.

### EXT-152: `--content-digest` silently skips verification when `--compressed` decodes the body

- **Severity:** Low · **Confidence:** Confirmed (2 runs) · **Area:** extension option `--content-digest`
- **Mock:** an HTTP server on `127.0.0.1:39890`: `/gz?m=bad` returns a gzip body with `Content-Encoding: gzip` and a wrong `Content-Digest: sha-256=:eHh4…:` (32 bytes of `x`).
- **Repro:**
  ```
  curl -sS --content-digest "http://127.0.0.1:39890/gz?m=bad" -o o.bin -w "[%{exitcode}]\n"
  curl -sS --content-digest --compressed "http://127.0.0.1:39890/gz?m=bad" -o o.bin -w "[%{exitcode}]\n"
  ```
- **Expected:** the help says it "checks the server's digest fields against the response body"; RFC 9530 defines both digests over the encoded bytes, which curl has before decoding, so the check is possible — or, if skipped, the help says so.
- **Actual (.NET):** the first exits 56 with "Content-Digest sha-256 does not match"; the second exits 0 and prints nothing (the skip is noted only in a source comment).
- **Likely location:** `Extended/Features/ContentDigest/Curl.Extension.ContentDigest.UnitLibrary/ContentDigestTransferHook.cs` (`IsDecodedByCurl`): hash the bytes before decoding.
- **Acceptance check:** the second command exits 56 with the same message.
