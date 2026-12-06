---
id: BL-6440
title: Fix fitness finding STD-253 (PARTLY FIXED): Windows TLS 1.3 server that refuses the client certificate: the exit-56 text differs from curl
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TlsFailureMessages.cs, Transfer/Networking/Curl.Networking.UnitTests/FitnessStd253Tests.cs]
requirement: none
created: 2026-12-05
completed:
---
# BL-6440 — Fix fitness finding STD-253 (PARTLY FIXED): Windows TLS 1.3 server that refuses the client certificate: the exit-56 text differs from curl

## Goal

STD-253 from the outside fitness review of 2026-12-05T1410 no longer reproduces: Windows TLS 1.3 server that refuses the client certificate: the exit-56 text differs from curl. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-05T1410 (finding `STD-253`), run against commit `5742d1e64c` (v0.4.0-preview.10) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (3 runs each, two reviewers) · **Area:** HTTPS client-certificate refusal text, Windows build
- **Status:** the ghostunnel (Go TLS 1.3) cases of report 2026-12-04 now match curl 8.23.0 (a refusal with `--cacert`, and one through an HTTPS proxy with `--proxy-ssl-auto-client-cert`), and `--cacert` with no client certificate now prints `Recv failure: Connection was aborted` like curl. Two cases on an OpenSSL TLS 1.3 server still differ.
- **Server:** a Python `ssl` server on `127.0.0.1:P`:
  ```python
  import ssl, socket, threading
  ctx = ssl.SSLContext(ssl.PROTOCOL_TLS_SERVER)
  ctx.minimum_version = ssl.TLSVersion.TLSv1_3
  ctx.verify_mode = ssl.CERT_REQUIRED
  ctx.load_verify_locations('root.pem')
  ctx.load_cert_chain('leaf.pem', 'leaf.key')
  s = socket.socket(); s.bind(('127.0.0.1', P)); s.listen(20)
  def h(c):
      try:
          t = ctx.wrap_socket(c, server_side=True); t.recv(1000)
          t.sendall(b'HTTP/1.1 200 OK\r\nContent-Length: 2\r\n\r\nok')
      except Exception:
          pass
      c.close()
  while True:
      c, _ = s.accept(); threading.Thread(target=h, args=(c,), daemon=True).start()
  ```
  `leaf.pem` is issued by a self-signed `root.pem`, SAN `localhost, 127.0.0.1, ::1`, no CDP, no AIA. No certificate in the Windows user store is issued by `root.pem`.
- **Repro:**
  1. `curl-port -sS --ssl-no-revoke --cacert root.pem --ssl-auto-client-cert https://localhost:P/` (both curls send a certificate from the Windows store; the server rejects it with an `unknown_ca` alert after the handshake)
  2. `curl-port -sS --ssl-no-revoke -k https://localhost:P/`
- **Expected (`C:\Windows\System32\curl.exe` 8.23.0), both exit 56:**
  1. `curl: (56) Recv failure: Connection was aborted`
  2. `curl: (56) schannel: failed to read data from server: SEC_E_ILLEGAL_MESSAGE (0x80090326) - This error usually occurs when a fatal SSL/TLS alert is received (e.g. handshake failed). More detail may be available in the Windows System event log.`
- **Actual, both exit 56:**
  1. `curl: (56) schannel: failed to read data from server: SEC_E_UNTRUSTED_ROOT (0x80090325) - The certificate chain was issued by an authority that is not trusted.`
  2. `curl: (56) schannel: failed to read data from server: SEC_E_CERT_UNKNOWN (0x80090327) - An unknown error occurred while processing the certificate.`
- **Cause:** curl's text follows what the socket actually delivered (a decrypted alert, or WSAECONNABORTED). The port picks a fixed text from whether the peer was verified and whether a client certificate was presented (`SchannelRefusedCertificateReadFailure` / `SchannelNoCertificateReadFailure`, BL-6422).
- **Likely location:** `Transfer/Networking/Curl.Networking.UnitLibrary/TlsFailureMessages.cs`, the branch ending `presentedClientCertificate ? SchannelRefusedCertificateReadFailure : SchannelNoCertificateReadFailure` (around lines 172–184), and `SchannelHandBuiltAlertReadFailure`. Derive the text from the real read outcome.
- **Acceptance check:** repro 1 prints `curl: (56) Recv failure: Connection was aborted`; repro 2 prints the SEC_E_ILLEGAL_MESSAGE text above; both exit 56; the ghostunnel cases of report 2026-12-04 still print the SEC_E_ILLEGAL_MESSAGE text.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [ ] repro 1 prints `curl: (56) Recv failure: Connection was aborted`; repro 2 prints the SEC_E_ILLEGAL_MESSAGE text above; both exit 56; the ghostunnel cases of report 2026-12-04 still print the SEC_E_ILLEGAL_MESSAGE text.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Networking/Curl.Networking.UnitTests/FitnessStd253Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

## Log

- 2026-12-05: Created.
- 2026-12-06: Backlog -> Doing. Criteria at claim: e4e667c8 56ffd088 06ae493a efc6e1b7.
