# ADR-2024: Every attempt of one transfer keeps its handle's HTTP authentication

- Status: Accepted
- Date: 2026-12-28
- Task: BL-7518
- Decided by Claude under Stewart's delegation. Amends ADR-0692 and ADR-0699.

## Context

curl's `--retry` performs the same easy handle again, and libcurl keeps the handle's authentication state between performs: the scheme picked, and the
Digest nonce with its count. Measured with curl 8.24.0 on Linux and Windows (BL-7518 Notes): after a Digest or Basic answer whose connection died, the
next attempt sends `Authorization` with its first request (`nc` counted on), and a new challenge without `stale=true` gives `Digest authentication problem,
ignoring.` and ends the transfer with the 401. ADR-0692 and ADR-0699 gave that state to a library handle that builds its own contexts, and left the tool's
runner out, whose contexts come from a shared factory. So each attempt of the tool started afresh and answered the new challenge.

## Decision

- `KeptHttpAuthentication` holds all that a handle keeps: the challenges of a last 401, whether Digest stays available, the scheme picked, and the
  `Authorization` and `Proxy-Authorization` values of the last Digest answers.
- `ManagedEasyTransfer` makes it after each perform and gives it to `TransferContextFactory.Create` as an argument, so the tool's attempts get it too. The
  factory's three properties for it are gone.
- The Digest answers for the server go only to the host and port they were for; the proxy's go to every host. Either is dropped when the next perform sets
  other credentials, and the proxy's also with another proxy, as libcurl does (upstream test1588, test1589 and test1686).
- A kept or sent Basic answer does not bind the transfer: a 401 that offers only the other of Basic and Digest is answered afresh with that one, unless it
  offers Digest without `stale=true` while a nonce is held (`AnswersWithTheOtherScheme`). Curl used to end there with the 401, also within one transfer. The
  same rule holds for a forward proxy's 407 (BL-7542, amendment below).
- A second URL on the command line is another handle, in curl and in Curl, and starts afresh.

## Consequences

- A library handle that performs twice with the same credentials also sends its last Digest answer again, with `nc` counted on, as libcurl does.
- A transfer that fails where curl fails: Curl used to end such a retry with a 200.

## Amendment, 2026-12-28 (BL-7542): the forward proxy, and the nonce between hops

Decided by Claude under Stewart's delegation. Measured with curl 8.24.0 on Windows and Linux (BL-7542 Notes).

- `--proxy-anyauth` follows the server's rule for a 407: Basic refused by a Digest challenge, or the reverse, is answered with the other one, and Digest
  without `stale=true` ends the transfer while the proxy's nonce is held. Proxy credentials go only into `Proxy-Authorization`, to the proxy.
- The scheme a proxy picked is kept for every later hop and `--retry` attempt, so Basic is sent to it before any challenge, as the server's is.
- That a nonce is held is itself kept: the proxy's for every later hop and attempt, the server's for those to the same scheme, host and port. Before, only
  the answer last sent was kept, so a nonce followed by a Basic answer was forgotten and curl's end with the 401 was missed.
- A request that sent no answer, though an earlier hop picked a scheme, lets the next challenge be answered with any scheme allowed.

## Amendment, 2026-12-28 (BL-7549): the CONNECT tunnel, and hops that change between a forward proxy and a tunnel

Decided by Claude under Stewart's delegation. Measured with curl 8.24.0 on Windows and Linux (BL-7549 Notes).

- A tunnel's 407s follow the forward proxy's rule. It used to try each of Basic and Digest once; it now follows the proxy as often as that changes, and
  ends with exit 7 when the scheme sent is offered again, or Digest without `stale=true` while the proxy's nonce is held, whatever else is offered.
- A forward-proxy hop followed by a tunnel, or the reverse, still starts the second hop without `Proxy-Authorization` and answers its 407. curl sends the
  last answer at once, also a Basic one to another proxy, and gives up when that proxy refuses it. Curl needs one more request there, and succeeds where curl
  ends with the 407. No credential goes to a target or another proxy, so this stays as it is.

## Amendment, 2026-12-29 (BL-7596): the nonce after a refused Digest answer, by platform

Decided by Claude under Stewart's delegation. Measured with curl 8.24.0 and libcurl on Windows and with curl 8.24.0 on Linux (BL-7596 Notes).

- The two builds differ after a 401 with no `stale=true` refuses a Digest answer. The Schannel build (SSPI) keeps the answer's nonce and sends it again,
  counted on; the OpenSSL build takes the 401's nonce and counts from 1. Curl follows the platform (`IHttpAuthenticator.KeepsNonceOfRefusedDigestAnswer`).
- On both, a next transfer whose first answer is refused sends it once more before it gives up.
- A `stale=true` challenge replaces the nonce and starts the count again on both.

## Amendment, 2026-12-29 (BL-7609): the proxy's login after a refused Digest answer

Decided by Claude under Stewart's delegation. Measured with curl 8.24.0 on Windows and Linux (BL-7609 Notes), with `--proxy-digest` and
`--proxy-anyauth`, for `http` through `-x` and for a CONNECT (`-p`).

- A proxy's 407 follows the server's rule by platform, for a forwarded request and for a CONNECT: the Windows build keeps the answer's nonce, the
  Linux build answers the refusing 407's challenge from a count of 1 on the next transfer. After `stale=true` both take the new nonce.
- The next transfer of a refused handle sends its first login once more when it is refused (`ProxyDigestStaysAvailable`).
- So a refused CONNECT's `ConnectResult` carries the 407's challenges, and the next transfer's `ConnectTarget` carries what the handle kept. A hop
  after a redirect carries none of it, as before.

## Amendment, 2026-12-30 (BL-7641): a CONNECT's 407 whose reconnect fails

Decided by Claude under Stewart's delegation. Measured with curl 8.24.0 on Windows and Linux, `--proxy-digest` and `--proxy-anyauth`: a CONNECT's
407 closes the connection and connecting again is refused; the `--retry` attempt's first CONNECT answers that 407 with `nc=00000001`.

- Such a `ConnectResult` carries the 407's challenges too, with no `ProxyAuthorizationSent`, which tells it apart from a refused answer.
- The handle keeps them as unanswered challenges and drops any earlier proxy answer, which would otherwise be sent instead.
