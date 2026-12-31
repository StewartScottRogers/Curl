# ADR-1558: A verified Schannel read that decrypted a refusal alert is the aborted receive when a reset follows

- Status: Accepted
- Date: 2026-12-07
- Task: BL-6494
- Decided by Claude under Stewart's delegation.
- Extends BL-6440's read-ahead (`-k`) and BL-6390's status read text; ADR-1555 covers the hand-built route's handshake alerts, not this one.

## Context

The fitness review of 2026-12-07 (STD-253) ran `curl -sS -o NUL --ssl-no-revoke --cacert root.pem --ssl-auto-client-cert`
against a Python TLS 1.3 server that requires a client certificate and does not trust the one sent. curl 8.23.0
(Schannel) printed `curl: (56) Recv failure: Connection was aborted`; the `preview` build printed the decrypted alert's
status, `SEC_E_UNTRUSTED_ROOT`. A Python `ssl` server sends its alert and closes the socket with the client's request
still unread, so the close is a reset. Verifying the server, curl reads only after it has judged the chain and sent
the request, and by then the reset has thrown the alert away. Curl's native build reads sooner, so it gets the
alert before the reset comes.

Measured 2026-12-07 on Windows with System32 curl 8.23.0. The server was `openssl s_server -tls1_3 -Verify 1
-verify_return_error -no_ca_names` trusting a root that issued none of the store's certificates. It answered the
store's certificate with `unknown_ca`, which Schannel reports as `SEC_E_UNTRUSTED_ROOT`. It was reached directly and
through C# relays that close the client side when the server closes:

- s_server directly (alert, then a graceful end): curl, and Curl before and after the fix, print the
  `SEC_E_UNTRUSTED_ROOT` read text.
- Relay resetting the client at once (`Socket.Close(0)`), as a Python server does when it closes with Curl's
  request still unread (Curl sends its request with its final flight): the `preview` native build printed the status
  17 of 20 times and `Recv failure: Connection was reset` 3 times. With this fix the native build prints
  `Recv failure: Connection was aborted` 20 of 20 times. curl itself gets `(55) Send failure: Connection was reset`
  here, because the reset arrives before it writes its request.
- Relay closing the client side gracefully as soon as the server closes, having already taken the client's request
  (the shape curl meets at a Python server, since curl's request comes late): curl prints
  `Recv failure: Connection was aborted` 30 of 30 times, because its late request meets the closed socket and is
  reset. The same at 10 and 30 ms after the server closes. At 100 ms curl's request is taken first, and curl prints
  the status. The `preview` build printed the status 29 of 30 times and `Connection was reset` once. With this fix it
  still prints the status: its request was taken, so no reset ever comes.

## Decision

`SslStreamConnection` turns a decrypted alert into the aborted receive when all of these hold: the Schannel build,
the server verified (not `-k`), a client certificate requested and no plaintext read yet, and no HTTPS proxy's TLS
tunnel. It does so only if the connection then ends in a reset. To find out, it reads the transport once more
(`ConnectionStream.EndsInResetAsync`) and waits up to 10 ms, 250 ms before BL-7607 (`SslStreamConnection.AlertResetWait`, on the injected
`TimeProvider`). A reset or abort gives `Recv failure: Connection was aborted`. A graceful end, more bytes, or no end
within the wait leaves the status text.

The socket-end case (the reset reached SslStream before the alert was read) is now the aborted receive whether or not
a certificate was presented. Before, a certificate presented to a verified server left the platform's
`Recv failure: Connection was reset`.

## Consequences

Against a server that resets after its alert, the STD-253 repro prints what curl 8.23.0 prints, whichever of the two
reads wins the race. A server that keeps the connection open after its alert delays the error by up to 10 ms.
Curl still prints the status text against a server that takes Curl's request and then ends gracefully, where curl's
later request would have been reset (the graceful relays above). Telling that apart would mean writing to a failed
connection to see whether a reset comes back. This decision does not do that. Not measured: the Python server itself
(no Python here, by rule), and links slower than loopback. `FitnessStd253Tests` pins the probe and the read texts.

## Addition of 2026-12-29 (BL-7601): `-k` over TLS 1.2, and the `-v` lines

Measured on Windows with curl 8.24.0 (Schannel) and the native build, `-v --http1.1`, no client certificate, against
.NET servers on loopback that ask for one and refuse its absence. "At once" is Kestrel, or a server that closes 0 or
1 ms after its alert.

| Case | curl 8.24.0 | Curl before | Curl now |
| --- | --- | --- | --- |
| TLS 1.2, `-k`, closes at once | aborted receive, 59 of 60 | `SEC_E_DECRYPT_FAILURE`, 60 of 60 | aborted receive, 60 of 60 |
| TLS 1.2, `-k`, closes or resets 3 s later | `SEC_E_DECRYPT_FAILURE`, 40 of 40 | the same | the same |
| TLS 1.2, `-k`, closes 5 to 20 ms later | `SEC_E_DECRYPT_FAILURE`, 30 of 30 | the same | aborted receive, 30 of 30 |
| TLS 1.2, `-k`, resets 0 or 1 ms later | exit 55, 20 of 20 | aborted receive, exit 56 | the same |
| TLS 1.2, `-k`, resets 5 to 20 ms later | `SEC_E_DECRYPT_FAILURE`, 30 of 30 | aborted receive | the same |

curl's text follows whether its request has met the server's reset by the time it reads. So under `-k` over TLS 1.2
`SslStreamConnection` asks the read-ahead whether it has met a reset (`ConnectionStream.HasReadAheadMetResetAsync`),
and does not wait for one. Curl sends its request some tens of milliseconds after the handshake, later than curl, so a server
on the same computer that closes 5 to 20 ms after its alert is now worded wrongly where it was right before. That is
accepted: a server closes with its alert, not milliseconds after it. Links slower than loopback were not measured.

An aborted receive is written once under `-v`, followed by `schannel: recv returned error 56`, as curl does; it was
written twice.

## Addition of 2026-12-29 (BL-7607): late closes, HTTPS proxies and exit 55

Measured on Windows with curl 8.24.0 (Schannel) and the native build, 20 runs each, `--http1.1`, no client certificate, against
.NET servers on loopback that close or reset 0, 2, 5, 20, 50, 200 or 3000 ms after their alert, over TLS 1.2 and TLS 1.3, with
`-k` and with `--cacert`: directly, and through an HTTPS proxy that ends its side with or without a reset. Curl's most frequent
answer is curl's in 48 of the 60 direct cases (two are Kestrel) and in 100 of the 112 through a proxy. With
`openssl s_server -Verify 1 -verify_return_error` both builds give the same answer in 80 of 80 runs.

What changed:

- **`AlertResetWait` is 10 ms.** curl verifies the server for about 15 ms after the handshake, sends its request and reads at once. It
  loses the alert only to an end that came by then, so with a close or reset 50 ms or more after the alert it names the status.
- **Inside an HTTPS proxy's tunnel the alert's status is named**, as it is directly. BL-5388 had made every such read an
  aborted receive; curl gives that in none of these cases' majorities.
- **With the server verified, a request that met the reset ends with exit 55**, `Send failure: Connection was reset`. curl does not read
  after a failed send. `SslStreamConnection` then lets the read that the HTTP handler makes for the send's reason fail plainly.

What still differs, all in the text or in 55 for 56, never in whether the transfer fails:

| Case | curl 8.24.0 | Curl | Why it stays |
| --- | --- | --- | --- |
| `--cacert`, TLS 1.3, Kestrel | aborted receive | the alert's status | Curl's request reaches the server before the close, so no reset ever comes |
| `--cacert`, TLS 1.3, reset 0 to 5 ms after the alert; through a proxy also a close | exit 55 | aborted receive; through a proxy the status | Curl's request has already been sent, so its send does not fail |
| `-k`, TLS 1.2, close or reset 5 to 20 ms after the alert | `SEC_E_DECRYPT_FAILURE` | aborted receive (at 50 ms, about half the runs) | Windows builds the certificate chain inside `SslStream`, so Curl's request comes about 30 ms after the handshake, curl's after about 1 ms |
| `-k`, TLS 1.2, reset 0 to 2 ms after the alert | exit 55, or at 2 ms mixed | aborted receive, exit 56 | the same; Curl cannot tell this reset from one at 5 ms |
| `--cacert`, TLS 1.2, reset 20 ms after the alert | exit 55 | aborted receive | the two requests are a few milliseconds apart |

To match these, Curl would have to delay its request, or guess from the address that the server is on the same computer.
With a client certificate from a file the hand-built client answers; the addition of BL-7630 below says how. Links slower than loopback were not measured.

## Addition of 2026-12-29 (BL-7630): `--cert` from a file over TLS 1.2

Measured on Windows with curl 8.24.0 (Schannel) and the native build, 20 runs a case, against a .NET server on loopback that asks for a
certificate, refuses in its validation callback, then closes or resets after 0, 2, 5, 20, 50, 200 or 3000 ms, with `-k` and with
`--cacert`. The PKCS#12 file was made by OpenSSL 3.5; one that .NET exported fails in curl at `AcquireCredentialsHandle` (exit 35,
ADR-2034) and Curl presents it all the same (ADR-1240).

curl names the alert `SEC_E_DECRYPT_FAILURE`, loses it to a close or reset that comes at once (the aborted receive), and ends with
exit 55 when its request met the reset. The hand-built client now does the same over TLS 1.2 once a certificate was asked for and
until plaintext comes: it words every alert so, asks how the connection ends under `-k` too, and reads nothing after a send that met
the reset. Curl's most frequent answer is curl's in 23 of the 28 cases. TLS 1.3 is unchanged: curl fails there before it sends a
request.

| Case | curl 8.24.0 | Curl | Why it stays |
| --- | --- | --- | --- |
| `--cacert`, close 2 or 5 ms after the alert | aborted receive in 13 and 11 of 20 | `SEC_E_DECRYPT_FAILURE` | Curl's request reaches the server before the close, so no reset comes |
| `-k` and `--cacert`, reset at once; `--cacert`, reset 2 ms later | exit 55 in 20, 20 and 13 of 20 | aborted receive; at 2 ms the status | Curl's request has already been sent, so its send does not fail |

## Addition of 2026-12-29 (BL-7631): nothing sent

An `imaps` client sends nothing before the server's greeting. There curl 8.24.0 (Schannel) words the lost receive
`Recv failure: Connection was reset`, not `aborted`: Winsock aborts a connection whose own bytes the reset refused. So both clients now
word it `reset` while nothing has been written on the TLS connection. Under `-k` over TLS 1.2 they also no longer ask whether the
read-ahead has met a reset then, because curl is waiting when the alert comes and reads it.

Measured as for BL-7601, 20 runs a case, `imaps://`, close and reset after 0 to 3000 ms, `-k` and `--cacert`. Curl's most frequent answer
is curl's in 26 of 28 cases without a certificate (before: the reset cases at 0 to 5 ms were all worded `aborted`). The two left are
`-k` with a reset 2 or 5 ms after the alert, where curl names the status and Curl, reading later, has lost the alert to the reset and says
`reset`. With `--cert` from a file (resets after 0, 2, 5 and 20 ms) it is curl's in 7 of 8: `--cacert` at 2 ms is `reset` in 14 of 20
in curl and the status in Curl.

## Addition of 2026-12-29 (BL-7638): a response waiting behind a failed upload write

BL-7630 had the hand-built client read nothing after a send that met the reset, which lost a response already received. It now reads
first, as `SslStreamConnection` does. Only a read that finds the alert, a reset or a bare end fails with `RequestMetResetException`, and
the HTTP handler then keeps the failed write as the reason, for the body as for the head. Under `-k` the hand-built client also reads
ahead over TLS 1.2 once a certificate was asked for, as `SslStreamTlsProvider` does.

Measured on Windows with curl 8.24.0 (Schannel), 10 runs a case, `-k --cert` from an OpenSSL PKCS#12 file, `-T` of 8 MB, with
`Record-CurlExchange.ps1 -Tls -TlsRequestClientCertificate -RespondAfterBodyBytes <n> -ResetWithoutDraining`:

| The server resets after | curl 8.24.0 | Curl |
| --- | --- | --- |
| a `413`, after the head or after 100000 body bytes, with and without `Expect` | the `413`, exit 0 | the same, 30 of 30 |
| the head, with no answer | exit 56, `Recv failure: Connection was reset` | the same |
| 100000 body bytes, with no answer | exit 55, `Send failure: Connection was reset` | exit 56, `Recv failure: Connection was reset` |

The last case differs because Curl's pending read meets the reset before a write fails. It does so with no certificate request too.

## Addition of 2026-12-30 (BL-7643): a reset that meets an HTTPS upload part way

Measured on Windows with `Record-CurlExchange.ps1 -Tls -RespondAfterBodyBytes <n> -ResetWithoutDraining`, an empty response, `-k -T` of
8 MB, against curl 8.23.0 (Schannel). curl ends with exit 55, `Send failure: Connection was reset`, once any body byte is being sent:
after 1000, 100000 and 2000000 bytes (20 of 20 each), with `-H Expect:` after the head alone, and when the server stopped reading for 3 s
before the reset. After the head alone with the `100 Continue` wait it ends with exit 56. The official curl 8.24.0 (LibreSSL) gives 56
after 100000 bytes (20 of 20), and is the reference off Windows.

So on Windows, over TLS, when a socket error failed the read of the response with nothing received and it is what stops a piece of the
body, `HttpEarlyResponseConnection` fails the send, exit 55. After a certificate request the TLS connection words that read itself
(`Recv failure: Connection was aborted`, or the read-ahead's `reset`), so `MissingCloseNotifyException.ReadFailure` carries the failed
read for the send to be worded from. Curl then gives curl's answer in 20 of 20 runs without a certificate, 20 of 20 with one requested
(curl 19 of 20), and 8 of 8 with `--cert` from a PKCS#12 file. This replaces the last row of the BL-7638 addition.
