# ADR-1579: An --anyauth stdin upload already read at the 401 follows the platform's seek of stdin

Status: Accepted. Decided by Claude under Stewart's delegation.

## Context

STD-382 (BL-6569): `--anyauth -T -` where the server reads the whole body before it answers 401. Curl stopped at the 401 with exit 0 (ADR-0034 refused to resend a stdin body it had read). curl 8.23.0 rewinds the upload before the authenticated retry with the tool's seek callback, an `lseek` of descriptor 0:

- Linux (and WSL 8.18), stdin a pipe: the seek fails, `curl: (65) seek callback returned error 2`, `[401 1 25 65]`.
- Windows (System32 8.23.0): the C runtime's seek succeeds even on a pipe, `Need to rewind upload for next request`, then the authorised request carries a 0-byte chunked body (stdin is at its end): `ok len=0 [200 1 5 0]`.

## Decision

Match each platform, with no new probe: `StandardInputUploadStream` already says whether curl's seek of stdin would succeed (`IRewindableUpload.CanRewind`, ADR-0524, ADR-1373). When a 401 or 407 retry is due and a stdin stream that cannot seek was read:

- `CanRewind` false (a pipe off Windows): the retry fails before it connects with exit 65 `seek callback returned error 2` (`RewindForResend` returns the failure, as ADR-0279 does for a refused stream).
- `CanRewind` true (Windows): the retry is sent on, reading stdin from where it is, so it carries the empty rest of the body.

A stream that does not implement `IRewindableUpload` keeps ADR-0034's answer: the 401 is the result.

## Consequences

`FitnessStd382Tests` pins both outcomes with fakes, platform-neutral. The expected results are the finding's measurements of curl 8.23.0; they were not re-measured here, and no live run was made. Stdin redirected from a regular file (curl's seek succeeds and it resends the whole file) is rewound by Curl too (STD-392, BL-6613): StandardInputUploadStream.Over gives a RewindableStandardInputUploadStream (an IUploadRewinder) when stdin seeks - the injected stream itself, or the process's descriptor opened as a FileStream (GetStdHandle on Windows, descriptor 0 elsewhere) - and its RewindToStart seeks that stream to 0 and reads from it from then on. A pipe, terminal or closed stdin gets the plain stream and keeps the outcomes above. Measured with the built curl.exe against a loopback mock on Windows: the file form prints ok len=25 and [200 36 ...], the pipe form ok len=0 and [200 5 ...]. FitnessStd392Tests pins the rewind.
