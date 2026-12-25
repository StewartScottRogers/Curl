# ADR-1694: An `smb://` upload with `-a` or `-C` adds to the end of the remote file and never truncates it

- Status: Accepted
- Date: 2026-12-22
- Task: BL-6990
- Decided by Claude under Stewart's delegation.

## Context

`smb` and `smbs` are an extension (ADR-1528): curl 8.24.0 has no SMB, so this is judged by the options' help, not by
curl. `-a` is "append to target file when uploading" and `-C` is "resume transfer offset". The handler opened every
upload with `FILE_OVERWRITE_IF`, so `-a -T` and `-C N -T` replaced the remote file and exited 0 (fitness finding
EXT-236). SMBv1 can do what was asked: `NT_CREATE_ANDX` with `FILE_OPEN_IF` truncates nothing and reports the file's
size, and `WRITE_ANDX` takes an offset. So the option is honoured rather than refused.

## Decision

- With `-a`, `-C N` (N above 0) or `-C -`, the file is opened with `FILE_OPEN_IF`, which creates a missing file, and
  every write starts at the size the open response reports or later.
- `-C N` skips N bytes of the source first and `-C -` as many as the remote file holds, then the rest is added at the
  end, as curl's FTP upload does (`APPE`). A given N is never used as the place to write, so it cannot overwrite.
- With nothing left to send, no write is made and the transfer succeeds.
- Such an open shares the file for reading only, so no other client writes while the end is being added to. A file
  another client already holds open for writing is refused by the server, and nothing is written.
- A negative file size from the server is exit 8 with nothing written.
- Without these options the upload is unchanged (`FILE_OVERWRITE_IF`, sharing everything).

## Consequences

`SmbAppendAndResumeUploadTests` pins it. `-C N` with an N other than the remote size leaves a gap or a repeat in the
content, as the same command does over FTP. A refused open reports exit 78 or 9, as every refused open does.