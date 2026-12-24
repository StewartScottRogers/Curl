---
id: BL-7211
title: Re-check the 15 fitness findings on extended protocols and options fixed since preview.30
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Documentation/Known-Upstream-Curl-Defects.md]
requirement: none
created: 2026-12-23
completed: 2026-12-23
---
# BL-7211 — Re-check the 15 fitness findings on extended protocols and options fixed since preview.30

## Goal

The 15 findings below no longer reproduce in a build of the current branch when the reviewer's own steps are run.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). The review tested `v0.4.0-preview.30`. Tasks closed since then fix these findings, but only a run of the reviewer's steps shows that nothing in them was missed: some say more than the finding the fix was written from. EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl.

`P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The review's evidence for each:

| ID | Status in preview.30 | Evidence |
| --- | --- | --- |
| EXT-217 | Medium | amqp and amqp1 acknowledge a short message that never reached stdout |
| EXT-246 | Medium | `-C`, `-r` and `--max-filesize` are ignored by the messaging protocols; `-C -` corrupts the local file |
| EXT-247 | Medium | an mcp result with a line over 65,536 bytes is lost after the tool ran |
| EXT-248 | NOT FIXED | Win 2x, Linux 2x; A throttled Kafka consume exits 8, with nothing or part of the data written. (BL-7031 is open.) |
| EXT-249 | NOT FIXED | Windows, Linux; Server closes after the first request: no exit without `-m` (killed after 8 s on Windows, 7 s on Linux). With `-m 4`: exit 28. |
| EXT-250 | Medium | socketio, signalr, nats and amqp1 exit 0 with a missing or partial result |
| EXT-251 | Medium | smb uploads with a non-ASCII name create a garbled name, exit 0 |
| EXT-254 | NOT FIXED | Lin, Win; A normal chain without the root is still refused with 60. Port task BL-7035 is still in Backlog. |
| EXT-256 | Medium | `--replay` ignores ranges, and with `-C -` corrupts the file |
| EXT-257 | Low | `--http-file` sends a `<@ file` body line as text |
| EXT-259 | Low | `--ohttp-relay` without `--ohttp-keys` shows the client's address to the target, and the help does not say so |
| EXT-261 | Low | amqp1 accepts and discards a message whose body it cannot print |
| EXT-262 | Low | the plugin protocol drops a given password without notice when the URL names a user |
| EXT-263 | NOT FIXED | Win, Linux; All three parts still reproduce. (BL-7061 is open.) |
| EXT-273 | Medium | `--dns-over-tls` lookups bypass the proxy given with `-x`, and the help does not say so |

The findings, verbatim:

### EXT-217 [Medium] (NOT FIXED): Amqp and amqp1 acknowledge a short message that never reached stdout

- **Severity / confidence:** Medium (one message lost per failed receive, though exit 23 is reported), Confirmed.
- **Area / platforms:** amqp, amqp1. Windows and Linux.
- **Set-up:** RabbitMQ 4.4.0 with 4 short messages in queue `q`. amqp1 was also confirmed on ActiveMQ Artemis 2.44.0.
- **Repro:** `curl -q -sS -u guest:guest amqp://127.0.0.1:P/%2F/q | true` and `curl -q -sS -u guest:guest amqp1://127.0.0.1:P/%2Fqueues%2Fq | true`. On Linux also with `> /dev/full`.
- **Expected:** exit 23 and the message stays queued, as stomp now does (ADR-1688).
- **Actual:** exit 23, `curl: Failed writing body`, and the message is gone. `-o /dev/full` and `-o nodir/x` correctly keep it.
- **Likely source:** the amqp and amqp1 client flows do not call `OutputDeliveryConfirmation.FlushConfirmingDeliveryAsync` before they acknowledge. Only stomp does.
- **Acceptance check:** after each command the queue still holds 4, for both protocols, on Windows (`| true`) and Linux (`| true`, `> /dev/full`).

### EXT-246 [Medium] (NOT FIXED): `-C`, `-r` and `--max-filesize` are silently ignored

- **Severity / confidence:** Medium (exit 0 with a corrupted file), Confirmed.
- **Area / platforms:** redis, amqp, amqp1, stomp, kafka, nats, signalr. Windows and Linux.
- **Set-up:** a Redis server on P with key `k` = `0123456789`, and a file `f` holding `ABCDE`.
- **Repro:**
  1. `curl -q -sS -C - redis://127.0.0.1:P/k -o f`
  2. `curl -q -sS -r 2-4 redis://127.0.0.1:P/k`
  3. `curl -q -sS --max-filesize 4 redis://127.0.0.1:P/k`
- **Expected:** the option works, or it is refused before the output is touched. `--max-filesize` exits 63.
- **Actual:** `f` becomes `ABCDE0123456789`. The other two return all 10 bytes. All exit 0.
  - `--max-filesize` is also ignored by amqp and amqp1 (exit 0, and the message is removed from the queue), kafka, nats and signalr.
  - stomp ignores it too: it writes and acknowledges the message, then runs until `-m` (exit 28).
- **Likely source:** each protocol handler; there is no shared check of resume offset, range and size limit.
- **Acceptance check:** the first two give the right bytes, or a non-zero exit with `f` unchanged. The third exits 63, and amqp, amqp1 and stomp leave an oversized message queued.

### EXT-247 [Medium] (NOT FIXED): Mcp loses results with an event-stream line over 65,536 bytes

- **Severity / confidence:** Medium, Confirmed. **Platforms:** Windows, Linux.
- **Repro:** `body.json` = `{"name":"echo","arguments":{"message":"<66000 x>"}}`; `curl -sS mcp://127.0.0.1:P/mcp -d @body.json` against the "everything" server.
- **Expected:** the text, exit 0. mcp+stdio delivers 200,000 characters without trouble.
- **Actual:** `curl: (8) An event stream line is longer than 65536 bytes.` The tool has already run.
- **Source:** `McpEventStreamReader.cs` line 92 uses `McpHttpConnectionReader.MaxLineLength`.
- **Acceptance:** 66,000 and 1,000,000 characters print whole.

### EXT-248 [Medium] (NOT FIXED): Kafka consume fails when the broker throttles the client

- **Severity / confidence:** Medium, Confirmed.
- **Area / platforms:** kafka. Windows and Linux.
- **Set-up:** `apache/kafka:4.4.0`, a topic `t` holding 6,000,010 bytes of output, and a default client quota of `consumer_byte_rate=500000`.
- **Repro:** `curl -q -sS -m 60 kafka://127.0.0.1:P/t -o out.bin`
- **Expected:** exit 0 with 6,000,010 bytes. A throttled broker returns an empty fetch response with a throttle time, and the client should wait and fetch again.
- **Actual:** exit 8, `Kafka response holds 0 entries where the request named one`. One run wrote 3,000,005 bytes, the others none. Without the quota: exit 0, all bytes.
- **Likely source:** `KafkaResponses.ReadFetch` / `ExpectOne`, and `KafkaClientFlow.ConsumeAsync`.
- **Acceptance check:** the repro exits 0 with the same bytes as without the quota.

### EXT-249 [Medium] (NOT FIXED): Smb hangs when the server closes the connection

- **Severity / confidence:** Medium, Confirmed (Windows, Linux).
- **Repro:** a TCP listener on P reads the first request and closes; `curl -sS -u a:b smb://127.0.0.1:P/s/f`. An `-a -T` upload hangs too.
- **Expected:** a prompt receive error such as exit 56.
- **Actual:** no exit without `-m`; exit 28 with it. A real Samba session cut mid-transfer also waits for `-m`.
- **Likely source:** `SmbMessageReader.WaitUntilCancelledIfClosedAsync` waits forever on a zero-byte read, on purpose.
- **Acceptance:** exits non-zero within 2 s without `-m`.

### EXT-250 [Medium] (NOT FIXED): Exit 0 with a missing or partial result when a peer ends the exchange early

- **Severity / confidence:** Medium, Confirmed.
- **Area / platforms:** socketio, signalr, nats, amqp1. Windows and Linux.
- **socketio** (`SocketIoSession.RunAsync`)
  - Set-up: a mock completes the handshake, sends `42["first",1]`, then sends half a WebSocket frame, closes TCP, or sends Close 1011.
  - Repro: `curl -q -sS socketio://127.0.0.1:P/`
  - Actual: prints the event, exit 0.
- **signalr** (`SignalRHubSession.ReadUntilEndAsync`)
  - Set-up: a mock hub reads the invocation, then sends `{"type":7}` or Close 1011 with no completion.
  - Repro: `curl -q -sS signalr://127.0.0.1:P/hub -d '{"type":1,"target":"X","arguments":[]}'`
  - Actual: no output, exit 0. A stream cut after one item also exits 0.
- **nats** (`NatsSession`)
  - Set-up: JetStream stream `S` with an empty pull consumer `D`.
  - Repro: `curl -q -sS "nats://127.0.0.1:P/%24JS.API.CONSUMER.MSG.NEXT.S.D?request" -d '{"batch":1,"no_wait":true}'`
  - Actual: status 404 (or 408 with `expires`) is shown as empty output, exit 0.
- **amqp1** (`Amqp1ClientFlow`)
  - Set-up: a mock sends a first transfer `HALF` with more=true, then a transfer with aborted=true.
  - Repro: `curl -q -sS amqp1://127.0.0.1:P/q`
  - Actual: `HALF` is written and `accepted` is sent. **New detail:** with no following message it exits 0; with one it exits 8.
- **Expected:** a non-zero exit naming the cause. AMQP 1.0 requires an aborted delivery to be discarded.
- **Acceptance check:** every case above exits non-zero, nats names the 404 or 408 status, and amqp1 never prints `HALF`.

### EXT-251 [Medium] (NOT FIXED): Smb names outside ASCII cannot be read, and uploads create garbled names

- **Severity / confidence:** Medium, Confirmed (Windows; code shared with Linux).
- **Set-up:** Samba with NT1 on P, share `share`.
- **Repro:** `curl -sS -u alice:alice -T a.txt "smb://127.0.0.1:P/share/%C3%B1ame.txt"`, then list the share on the server.
- **Expected:** the server lists `ñame.txt`.
- **Actual:** exit 0, and the server lists a garbled name. The port reads the file back under the same URL, which hides the fault. I did not recreate a server-side non-ASCII file to retest reading.
- **Likely source:** `SmbUrlPath` and `SmbOpenRequest` send raw UTF-8 without the SMB1 Unicode flag.
- **Acceptance:** the server lists `ñame.txt`, and a file created there as `höhe.txt` downloads with exit 0.

### EXT-254 [Medium] (NOT FIXED): `--mldsa-verify` refuses a normal chain that leaves out the root

- **Notation:** `curl` is the .NET build. Win = Windows build (Schannel); Lin = Linux build (OpenSSL).
- **Severity / confidence:** Medium (raised from Low: a good server is refused, never a bad one accepted), Confirmed (Lin; Win for an EC leaf under ML-DSA issuers)
- **Area:** `--mldsa-verify`
- **Set-up:** An ML-DSA-65 root (`root-mldsa.pem`), an intermediate and a leaf for localhost. `openssl s_server -accept P -cert leaf.pem -key leaf.key -cert_chain int.pem -www`
- **Repro:** `curl --cacert root-mldsa.pem --mldsa-verify https://localhost:P/`
- **Expected:** 200. RFC 8446 section 4.4.2 lets a server omit the trust anchor, and the root is given with `--cacert`.
- **Actual:** `curl: (60) --mldsa-verify: the issuer of certificate 1 is not in the server's chain, so its ML-DSA signature cannot be verified`. Without the option: 200. When the server also sends the root: 200. On Windows a pure ML-DSA chain already fails in the TLS handshake (exit 35), so only the EC leaf case applies there.
- **Likely source:** The ML-DSA chain check looks for issuers only among the certificates sent, not in the `--cacert` store.
- **Acceptance:** The repro returns 200. With a different ML-DSA root in `--cacert` it exits 60.
- **Second check by the orchestrator:** reproduced on Linux: 200 without the option, 60 with it, 200 again when the server also sends the root.

### EXT-256 [Medium] (NOT FIXED): `--replay` ignores ranges, and with `-C -` corrupts the file

- **Severity / confidence:** Medium, Confirmed. **Platforms:** Windows, Linux.
- **Repro:**
  - `curl --record rq URL -o x`, then with the first 100 bytes of the file in `rp`: `curl -sS --replay rq -C - URL -o rp`
  - `curl --record rec -r 0-4 URL; curl --replay rec -r 5-9 URL`
- **Expected:** a non-zero exit, or the right bytes.
- **Actual:** `rp` is 16100 bytes instead of 16000, exit 0. The range case gives bytes 0-4, exit 0, and a recorded range also answers a request with no range.
- **Also (Windows):** `--max-filesize 10` is ignored on replay, and a second `-T` upload with different content gets the first upload's answer. ADR-1135 lists only headers and `-F` bodies as outside the key.
- **Source:** `ExchangeKey.For`, `RecordReplayTransferHook.ReplayAsync`.
- **Acceptance:** each command exits non-zero or gives the correct bytes, and `rp` is never longer than the file.

### EXT-257 [Low] (NOT FIXED): `--http-file` sends `<@ file` as text

- **Severity / confidence:** Low, Confirmed. **Platforms:** Windows, Linux.
- **Repro:** a `.http` file with `POST http://127.0.0.1:P/echo`, `Content-Type: text/plain`, a blank line and `<@ body.txt`; `curl -sS --http-file r.http`
- **Expected:** the file's content with variables filled in, or an error.
- **Actual:** the server receives `<@ body.txt`, exit 0. A `< ./file` line inside a multipart body is also sent as text. `QUERY url` and `get url` give `(6) Could not resolve host: QUERY`.
- **Source:** the HttpFile parser.
- **Acceptance:** the file's content arrives, or a non-zero exit.

### EXT-259 [Low] (NOT FIXED): The help does not warn that `--ohttp-relay` without `--ohttp-keys` contacts the target directly

- **Notation:** `curl` is the .NET build. Win = Windows build (Schannel); Lin = Linux build (OpenSSL).
- **Severity / confidence:** Low, Confirmed (Win)
- **Area:** Oblivious HTTP help
- **Set-up:** An HTTP server on P that logs requests. Any relay URL R.
- **Repro:** `curl --ohttp-relay R http://127.0.0.1:P/secretpath`, then `curl --extended-help all`
- **Expected:** The help says the key configuration is fetched directly from the target, which shows it the client's address, and that `--ohttp-keys` avoids this.
- **Actual:** P receives `GET /.well-known/ohttp-gateway` directly from the client. The `ohttp-relay` entries in `--extended-help` and `--ai-help` do not mention it.
- **Likely source:** The `ohttp-relay` entry in `ExtensionDescriptionCatalogue`.
- **Acceptance:** Both help outputs contain the warning.

### EXT-261 [Low] (NOT FIXED): Amqp1 accepts and discards a message whose body it cannot print

- **Severity / confidence:** Low, Confirmed.
- **Area / platforms:** amqp1. Windows and Linux.
- **Set-up:** a mock sends one unsettled message whose amqp-value body is a map (`{"k1":"val1"}`) or a list.
- **Repro:** `curl -q -sS amqp1://127.0.0.1:P/q -w '%{exitcode} %{size_download}'`
- **Expected:** the value is written, or an error is given and the message is not accepted.
- **Actual:** `0 0`, no output, and an `accepted` disposition.
- **Likely source:** `Amqp1ClientFlow`.
- **Acceptance check:** both bodies are written, or the command exits non-zero and the mock sees no `accepted`.

### EXT-262 [Low] (NOT FIXED): Plugin drops a `-u` or netrc password when the URL names a user

- **Severity / confidence:** Low, Confirmed. **Platforms:** Windows, Linux.
- **Repro:** `curl -sS -u nu:SECRET demo://nu@h/p` and `curl -sS --netrc-file nrc demo://nu@h/p`, with `machine h login nu password SECRET` in `nrc`.
- **Expected:** exit 4 before the helper runs, as happens for `demo://h/p`.
- **Actual:** exit 0. The helper gets `get demo://nu@h/p` and no password.
- **Source:** `HelperProtocolHandler.OptionRefusal`.
- **Acceptance:** both exit 4 and the helper does not start.
- **Note:** use a scheme of two or more letters on Windows. `x://h/p` now exits 3 there, as reference curl 8.24.0 does.

### EXT-263 [Low] (NOT FIXED): Misleading Kafka and plugin-helper errors

- **Severity / confidence:** Low, Confirmed.
- **Area / platforms:** kafka, plugin protocol. Windows and Linux.
- **Refused token:** SASL_PLAINTEXT listener with OAUTHBEARER.
  - Repro: `curl -q -sS --oauth2-bearer garbage kafka://127.0.0.1:P/t -d x`
  - Actual: exit 8, `error 34 (UNNAMED)`. Expected: 67. Source: `KafkaClientFlow.AuthenticateBearerAsync`.
- **Negative metadata port:** a mock broker answers Metadata with a negative port.
  - Repro: `curl -q -sS kafka://127.0.0.1:P/t`
  - Actual: exit 2 with .NET exception text. Expected: 8.
- **Early helper reply:** a helper `curl-proto-xq` on PATH prints `put`, `get`, an empty line and `error denied` without reading its input.
  - Repro: `curl -q -sS -T 3MB.bin xq://h/p`
  - Actual: exit 56, `Failure talking to curl-proto-xq` followed by `The pipe has been ended.` (Windows) or `Broken pipe` (Linux). On Linux a 10-byte upload fails the same way.
  - Expected: `curl-proto-xq: denied`. Source: `HelperExchange.RunAsync` / `WriteUploadAsync`.
- **Acceptance check:** exits 67 and 8 for the Kafka cases, and `denied` in the helper case on both platforms.

### EXT-273 [Medium] (new): `--dns-over-tls` does not use the proxy, and the help does not say so

- **Notation:** `curl` is the .NET build. Win = Windows build (Schannel); Lin = Linux build (OpenSSL).
- **Severity / confidence:** Medium, Confirmed (Win, twice). The port's Backlog already holds this as BL-7094, "not measured"; this is the measurement.
- **Area:** encrypted DNS and `-x`
- **Set-up:** A DoT server on localhost:P (certificate from `ca.pem`) resolving `a.test`. A logging SOCKS5 proxy on S. An HTTP server on H.
- **Repro:** `curl --cacert ca.pem --dns-over-tls localhost:P -x socks5://127.0.0.1:S http://a.test:H/`
- **Expected:** The lookup goes through the proxy, as `--odoh-proxy` lookups do by their help, or the help states that it is direct.
- **Actual:** Exit 0. The DNS server logs the query for `a.test`. The proxy log shows only `127.0.0.1 H` and no connection to P.
- **Likely source:** `Extended/Features/EncryptedDns/…/DnsOverTls/DnsOverTlsResolverHook.cs`
- **Acceptance:** The proxy log shows a connection to port P before the one to H.

## Acceptance criteria

- [x] Every finding above was run on each platform it names, and Notes gives its result.
- [x] Every one that still reproduces, wholly or partly, has its own task with what was measured; the others are named as fixed with their task.

## Notes

- 2026-12-23 (session lane 7), build of `work/dark-factory` at `b2085703aa`. Windows: `dotnet build Hosts/Curl/Curl.Console`, run with
  `dotnet run --no-build`. Linux: `dotnet publish -r linux-x64 --self-contained -p:PublishAot=false`, run in WSL. Servers ran in
  containers from images already on this computer; scripted peers are one C# stand-in of this session's (not committed).
  `P` is the server's local port. Each result below is Windows and Linux unless it says otherwise.
- EXT-217 FIXED (BL-7028). RabbitMQ 4.4.0, 4 messages in `q`; `curl -q -sS -u guest:guest amqp://127.0.0.1:P/%2F/q | true` and the
  `amqp1://.../%2Fqueues%2Fq` form, on Linux also `> /dev/full`: exit 23 every time, queue still 4. ActiveMQ Artemis not run.
- EXT-246 FIXED (BL-7029). Redis 7.4.12, `redis://127.0.0.1:P/0/GET/k`: `-C - -o f` exit 4, `f` unchanged; `-r 2-4` exit 4, no
  output; `--max-filesize 4` exit 63. The same three options on `amqp`, `amqp1`, `stomp` (RabbitMQ), `kafka` (4.4.0), `nats`
  (2.15.3, `$JS.API.INFO?request`) and `signalr` (stand-in): `--max-filesize 4` exit 63, `-r` exit 4, `-C -` with `-o f` onto a
  5-byte file exit 4 (`nats` and `signalr` with `-d`: exit 43), `f` unchanged. The oversized `amqp`, `amqp1` and `stomp` messages stayed queued.
- EXT-247 FIXED (BL-7030). `server-everything` 2.3.1 over streamable HTTP, `curl -q -sS mcp://127.0.0.1:P/mcp -d @body.json`:
  66,000 and 1,000,000 characters printed whole, exit 0.
- EXT-248 FIXED (BL-7031). Kafka 4.4.0, `consumer_byte_rate=500000` for the default client, topic of 6,000,006 bytes of output:
  `curl -q -sS -m 60 kafka://localhost:P/t -o out.bin` exit 0, bytes equal to the run without the quota, 14 to 18 s (two runs each).
- EXT-249 FIXED (BL-7032). Stand-in that reads the first request and closes: `curl -q -sS -u a:b smb://127.0.0.1:P/s/f`, and the same
  with `-a -T f`, exit 56 in under 0.15 s without `-m`. A real Samba session cut mid-transfer was not run.
- EXT-250 PARTLY (BL-7033). socketio half frame and TCP close exit 8; signalr `{"type":7}`, Close 1011 and cut after one item exit
  8; nats 404 and 408 exit 56 naming the status; amqp1 aborted, with and without a following message, exit 8 and no `HALF` on
  stdout. STILL REPRODUCES: socketio Close 1011 after the event, exit 0. Filed BL-7281.
- EXT-251 FIXED (BL-7034). Samba (`dperson/samba`, `server min protocol = NT1`, `ntlm auth = yes`):
  `curl -q -sS -u alice:alice -T a.txt smb://127.0.0.1:P/share/%C3%B1ame.txt` exit 0 and the server lists `ñame.txt` in UTF-8
  (the Linux run used `ñame-linux.txt`); a server-made `höhe.txt` downloads with exit 0.
- EXT-254 FIXED (BL-7035). `openssl s_server` 3.5.9, ML-DSA-65 root and intermediate, the server sending leaf and intermediate only;
  `curl --cacert root.pem --mldsa-verify https://localhost:P/`: Linux, ML-DSA and EC leaf, 200, and exit 60 with another ML-DSA
  root. Windows, EC leaf with `--ssl-no-revoke` (the test CA has no CRL): 200, and 60 with another root. Windows, ML-DSA leaf:
  exit 35, as the finding says. Windows without `--mldsa-verify`, EC leaf: exit 35, as Windows' own Schannel curl 8.23.0 does.
- EXT-256 PARTLY (BL-7060). HTTP stand-in: `--replay rq -C - URL -o rp` exit 7, `rp` stays 100 bytes; record `-r 0-4` then replay
  `-r 5-9`, or with no range, exit 7. STILL REPRODUCES: `--replay --max-filesize 10` exit 0 with 16000 bytes, and `--replay -T`
  with other content exit 0 with the first answer. Filed BL-7285.
- EXT-257 PARTLY (BL-7060). `--http-file`: `<@ body.txt` sends the file, `QUERY url` and `get url` send QUERY and GET, exit 0.
  STILL REPRODUCES: `< ./body.txt` inside a multipart part is sent as text, exit 0. Filed BL-7286.
- EXT-259 behaviour FIXED, help warning NOT added (BL-7037, ADR-1748). `--ohttp-relay R http://127.0.0.1:P/secretpath` is exit 2,
  `--ohttp-relay needs --ohttp-keys`, and the server logs no request. `--extended-help all` and `--ai-help all` neither warn nor say
  the keys are required. Filed BL-7288.
- EXT-261 FIXED (BL-7039). amqp1 stand-in with an amqp-value map, then a list: exit 23 (`-w` shows `23 0`), the stand-in sees
  `released`, no `accepted`.
- EXT-262 FIXED (BL-7061). `curl -q -sS -u nu:SECRET demo://nu@h/p` and `--netrc-file nrc`: exit 4 and the helper does not start.
- EXT-263 PARTLY (BL-7061). Kafka 4.4.0 SASL_PLAINTEXT OAUTHBEARER, `--oauth2-bearer garbage`: exit 67. A relay in front of it that
  turns the advertised port into -1: exit 8, `Kafka broker port -1 is out of range`. Helper that answers without reading: Windows
  `curl-proto-xq.cmd: denied`; STILL REPRODUCES on Linux, `Failure talking to curl-proto-xq: Broken pipe`. Filed BL-7287.
- EXT-273 FIXED (BL-7094). CoreDNS DoT, a logging SOCKS5 stand-in and an HTTP stand-in in one network namespace:
  `curl --cacert ca.pem --dns-over-tls localhost:P -x socks5://127.0.0.1:S http://a.test:H/` exit 0, the proxy logs a CONNECT to P
  and then one to H. Windows with `--ssl-no-revoke`.
- Summary: fixed EXT-217, 246, 247, 248, 249, 251, 254, 261, 262, 273. Partly: 250 (BL-7281), 256 (BL-7285), 257 (BL-7286),
  259 (BL-7288), 263 (BL-7287). Not run, as said above: ActiveMQ Artemis for 217, a real Samba cut mid-transfer for 249, real
  Socket.IO, SignalR and AMQP 1.0 servers for 250 and 261. macOS was not run; the review names Windows and Linux only.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: cb9eb4b3 70d3b3cb.
- 2026-12-23: Doing -> Done. Re-check finished: 10 of 15 findings fixed; the 5 partly fixed have BL-7281 and BL-7285 to BL-7288. No code changed, so no CI run is needed.
