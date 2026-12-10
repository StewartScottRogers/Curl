# ADR-1585: Expect: 100-continue ignores a 102 reply, and a 417 resend keeps a user-supplied Expect's wait

Status: Accepted. Decided by Claude under Stewart's delegation.

## Context

STD-383 (BL-6570), measured again on loopback with Windows curl 8.23.0 against a mock that answers at once:

- (a) `HTTP/1.1 102 Processing` during the wait for `100 Continue`: curl ignores it, waits the whole expect timeout, logs `* Done waiting for 100-continue`, then sends the body. Curl sent the body as soon as the 102 arrived.
- (b) `-d @f -H "Expect: 100-continue"` answered `417` to every request: curl resends 51 times on the one connection, each with the user's `Expect` line and each waiting again, and ends `curl: (47) Maximum (50) redirects followed`, `[417 47]`. A 417 then 200 shows the second request waiting the full second before the body (`Done waiting for 100-continue`). Curl (BL-260, curl 8.21.0) resent without the wait after a 417 that arrived during the wait, so it made 2 requests and ended `[417 0]`.

## Decision

Match curl 8.23.0 for both; the drop-in rule outweighs the saner 2-request answer, and the loop is bounded by `--max-redirs` (default 50), the machinery the 417-while-sending resend already used (BL-396).

- (a) `HttpContinueWaitConnection` skips an HTTP/1.x interim reply of 102 to 199 (head and blank line) and keeps the wait running on the same timer; the skipped bytes stay in the replay buffer for the response reader. `100 Continue` and final statuses act as before. Streams (HTTP/2, HTTP/3) are unchanged.
- (b) The resend after a 417 keeps a user-supplied `Expect: 100-continue` wait whether the 417 arrived during the wait or while the body was sent (`keepsCustomWait: true`).

## Consequences

`FitnessStd383Tests` pins both, platform-neutral, on fakes; `HttpContinueWaitConnectionTests` and the BL-260 test that pinned "no wait" on the resend are updated where they asserted the old behaviour. A server that always answers 417 now costs 51 requests, as with curl.
