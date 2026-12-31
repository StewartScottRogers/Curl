# Handover, 2026-12-31, session wrapped up

Check each line against GitHub before acting on it.

## Released

- `v1.0.2`: Stewart approved candidate `887a2f8998`; merged to `master` as `2034264a29` (pull request 536), CI passed
  there, tag pushed. The release is public and latest, the 16 packages are on nuget.org, and Surly's book is on it.
- After the tag, on `work/dark-factory` only: BL-7689 to BL-7691 (Windows reports a read or write Curl cancelled itself
  as a failure; the MASQUE one Surly saw, and the TCP cases).

## State

- Board: nothing in `Doing` or `Backlog`. BL-7647 and BL-7680 are `Deferred`: only a factory shift could measure them.
- Audit `20261230-132323` merged (pull request 535). Gap run `2026-12-31_0906`: 100% on Windows, Linux and macOS, no
  new tasks (pull request 537).
- No lanes running.

## Next

1. The macOS fast tests are still switched off (`SKIP_MACOS_TESTS`). Today the macOS jobs started, after waiting. Try
   deleting the variable and watch one full run.
2. Pull request 538 ("Standing delegation", opened by ohreallymedia against `master`) is not merged: it lets their
   messages count as Stewart's approval, so it waits for Stewart's own yes. The reporting line to the Surly Cookbook
   Author is to be confirmed with it.
3. One QUIC unit test (`a UDP socket's SocketException`) hung for 2 minutes in CI on `41c31d2c3a` and passed on the next
   commit. File it as a flaky-test task.
