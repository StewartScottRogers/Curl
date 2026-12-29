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
(`ConnectionStream.EndsInResetAsync`) and waits up to 250 ms (`SslStreamConnection.AlertResetWait`, on the injected
`TimeProvider`). A reset or abort gives `Recv failure: Connection was aborted`. A graceful end, more bytes, or no end
within the wait leaves the status text.

The socket-end case (the reset reached SslStream before the alert was read) is now the aborted receive whether or not
a certificate was presented. Before, a certificate presented to a verified server left the platform's
`Recv failure: Connection was reset`.

## Consequences

Against a server that resets after its alert, the STD-253 repro prints what curl 8.23.0 prints, whichever of the two
reads wins the race. A server that keeps the connection open after its alert delays the error by up to 250 ms.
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
