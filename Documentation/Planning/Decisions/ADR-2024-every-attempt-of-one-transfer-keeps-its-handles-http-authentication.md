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
  same rule for a forward proxy's 407 is not built: Curl does not track the nonce a proxy gave.
- A second URL on the command line is another handle, in curl and in Curl, and starts afresh.

## Consequences

- A library handle that performs twice with the same credentials also sends its last Digest answer again, with `nc` counted on, as libcurl does.
- A transfer that fails where curl fails: Curl used to end such a retry with a 200.