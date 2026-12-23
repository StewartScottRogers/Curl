# ADR-1790: smb says that the file is in use when an open is refused with a sharing violation

- Status: Accepted
- Date: 2026-12-23
- Task: BL-7083

Decided by Claude under Stewart's delegation.

## Context

curl 8.21.0 reports every refused open but `ERRnoaccess` as `Remote file not found`, exit 78. Uploads with `-a` or
`-C` deny other writers (ADR-1694), so a file another client holds would be reported as missing. SMB is an extension
here (ADR-1528), so it need not copy that.

## Decision

A tree connect or open refused with DOS `ERRbadshare` or `STATUS_SHARING_VIOLATION` ends with exit 9
(`REMOTE_ACCESS_DENIED`), `Remote file is in use by another client`, for a download as for an upload.

## Consequences

A script can tell a busy file, worth trying again later, from a missing one by the message and exit code.
