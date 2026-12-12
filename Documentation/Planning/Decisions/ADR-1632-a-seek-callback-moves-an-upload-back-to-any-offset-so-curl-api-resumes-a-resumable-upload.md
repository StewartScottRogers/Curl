# ADR-1632: A seek callback moves an upload back to any offset, so Curl.Api resumes a resumable upload

- Status: Accepted
- Date: 2026-12-11
- Task: BL-6731 (the Surly book's report of 2026-12-11T1720)
- Decided by Claude under Stewart's delegation.

## Context

`Curl.Api` hands every `CurlRequest.Body` to the managed engine as `CURLOPT_READFUNCTION` and `CURLOPT_SEEKFUNCTION`
(ADR-0634), which the engine wraps in a `SeekingCallbackReadStream` with the declared length. That stream answered
`CanSeek` but could move back only to 0 (the rewind `cr_in_rewind` does for a redirect or an authentication retry). The
`resumable-upload` extension (ADR-1401) keeps a seekable upload as a window over itself and, after a broken connection,
moves it back to the server's offset, so every resumption through `Curl.Api` threw `IOException: necessary data rewind
wasn't possible` - for a `byte[]`, a `MemoryStream` and a file alike. The console sends a `FileStream`, which seeks, and
copies stdin, so it resumed.

## Decision

- A `SeekingCallbackReadStream` moves back to any offset by calling the seek callback with that offset from
  `SeekOrigin.Begin`. libcurl's seek callback already takes any offset (`CURLOPT_RESUME_FROM` asks it for one), so this
  asks nothing of a callback libcurl does not. A result other than `CURL_SEEKFUNC_OK` fails the move with libcurl's
  `seek callback returned error <n>`. A stream rewound only by `CURLOPT_IOCTLFUNCTION`, or with neither callback, still
  moves back only to 0, as before.
- The extension copies an upload that answers `CanSeek` but is an unread `IUploadRewinder` whose rewind to the start
  fails: a `Curl.Api` stream that cannot seek but was given a length reaches the hook as such a stream, and its seek
  callback answers `CURL_SEEKFUNC_CANTSEEK`. The copy is the one ADR-1401 makes of stdin (memory, then a temporary file),
  so the upload resumes rather than being refused. Rewinding an unread upload to its start moves nothing.
- A body that still cannot move to the server's offset at a resumption (the ioctl-only case) ends the upload with exit 65
  (`CURLE_SEND_FAIL_REWIND`) and the body's own message, as a `ResumableUploadTransferException`, never an escaping
  `IOException`.

## Consequences

- Through `Curl.Api`, a resumable upload resumes from the server's offset for every body kind, as the console does.
- A `Libcurl` caller's seek callback can now be asked for a non-zero offset by a resumable upload; one that cannot seek
  there answers `CURL_SEEKFUNC_FAIL` or `CURL_SEEKFUNC_CANTSEEK` and the upload ends with exit 65.
