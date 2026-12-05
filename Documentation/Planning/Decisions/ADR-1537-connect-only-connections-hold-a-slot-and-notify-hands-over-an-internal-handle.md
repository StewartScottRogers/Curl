# ADR-1537: a connect-only connection holds its connection slot, a pool change forgets it, and an info-read notification hands over an internal handle

- Status: Accepted
- Date: 2026-12-03
- Decided by Claude under Stewart's delegation (BL-6278, gap finding GF-0102).

## Context

curl 8.23.0's libtest programs `lib2453`, `lib3107`, `lib3231` (cases 3231 and 3232) and `lib3234` check four
behaviours Curl did not have (upstream `lib/multi.c`, `lib/multi_ev.c`, `lib/url.c`):

1. `CURLMINFO_XFERS_DONE` counts the completion messages not yet read (`multi->msgsent`), so it drops back to 0
   once `curl_multi_info_read` returned the message. Curl counted every finished transfer not yet removed.
2. A transfer that ended with `CURLOPT_CONNECT_ONLY` keeps its connection open for the application. That connection
   still counts against `CURLMOPT_MAX_HOST_CONNECTIONS` and `CURLMOPT_MAX_TOTAL_CONNECTIONS`: a second transfer to the
   same host waits as pending (`CURLMINFO_XFERS_PENDING` 1) and starts once the application removes the connect-only
   handle. Curl let a finished entry stop counting.
3. Attaching a handle with a connect-only connection to another connection pool (`CURLOPT_SHARE` naming a share
   with `CURL_LOCK_DATA_CONNECT`) forgets the connection: `CURLINFO_CONN_ID` is -1, `CURLINFO_ACTIVESOCKET` is
   `CURL_SOCKET_BAD` and `curl_easy_send` answers `CURLE_UNSUPPORTED_PROTOCOL`.
4. `CURLMNOTIFY_INFO_READ` hands the notify callback the multi handle's own internal handle (`multi->admin`), not the
   application's: `curl_multi_remove_handle` answers `CURLM_BAD_EASY_HANDLE`, `curl_easy_setopt` answers
   `CURLE_BAD_FUNCTION_ARGUMENT` and `curl_easy_cleanup` does nothing. `CURLMNOTIFY_EASY_DONE` hands the application's handle.

## Decision

- Engine: `ManagedMultiTransfer` reports `TransfersDone` as the queued messages. `CanStart` counts an entry that finished
  holding an open connect-only socket (`TransferInfo.ActiveSocket` is not `CURL_SOCKET_BAD`) against both limits, and never
  as a multiplexed stream. `ManagedEasyTransfer.Options` lets go of its connect-only connection when `CURLOPT_SHARE`
  changes the share the handle is attached to (`ConnectOnlyConnection.Forget`); the dropped connection is closed by the next
  open or the handle's cleanup, because the options setter is synchronous. Curl's raw connect-only path already reports
  `CURLINFO_CONN_ID` -1, so only the socket and the raw send needed the change.
- Libcurl: `CurlMultiNotifyCallback(multi, notification, easy)` is the notify function `CurlMulti.SetOption` accepts beside
  the engine's `MultiNotifyCallback`, as for the socket and timer functions. It receives the application's `CurlEasy` for
  `EasyDone` and, for `InfoRead`, the multi handle's internal `CurlEasy` (`IsInternal`), made over a new engine transfer on the first
  notification and released by `curl_multi_cleanup`. `SetOption` on it answers `BadFunctionArgument`, `Dispose` does nothing, and
  `AddHandle` and `RemoveHandle` answer `BadEasyHandle`.
- The four libtest programs are ported as `Lib2453`, `Lib3107`, `Lib3231` and `Lib3234`.

## Consequences

Cases 2453, 3107, 3231, 3232 and 3234 join the ratchet. A program reading `XFERS_DONE` after `info_read` sees 0 as with
curl 8.23.0; a connect-only handle left in a multi handle now holds a limited connection until removed, as curl does.
