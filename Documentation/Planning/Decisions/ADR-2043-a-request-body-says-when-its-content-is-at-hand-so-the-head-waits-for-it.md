# ADR-2043: A request body says when its content is at hand, so the HTTP/1.x head waits for it

- Status: Accepted (2026-12-29, BL-7602)
- Decided by Claude under Stewart's delegation.

## Context

curl 8.24.0 sends an HTTP/1.x request head and the body that fits after it in one write of at most 65536 bytes
(measured on Windows and Linux: `-F`, `-d`, `--data-binary`, `-T`, plain and TLS, through a proxy and a CONNECT
tunnel). Curl holds the head for the first piece too, but sends it on its own when the first read of the body does not
finish at once, so that a server can answer while a source is silent. A `-F` file part is read asynchronously, so its
head often went out alone, and a server that answers on the head left `%{size_upload}` 0 where curl says the whole body.

A `Stream` cannot say whether a pending read waits on a disk or on someone who may never write.

## Decision

`StreamBody.IsContentAtHand` says that reading the content waits on nothing but this computer's memory and files. The
HTTP/1.x writer then waits for the first piece and sends the head with it. It is set for a form of fields, bytes and
files (`MultipartFormBodyBuilder`; not for standard input, a pipe or a callback part) and for a `-T` upload from a
file on disk (a seekable `FileStream`, or a wrapper that says so through `IContentAtHandSource`; BL-7611: being
seekable is not enough, as a libcurl read callback of declared length seeks and may pause). The default is false, which keeps the head-first behaviour for every
source that may be silent.

## Consequences

- A file on a slow disk or network share delays the head until its first piece has been read, as in curl.
- Standard input redirected from a file with bytes in it is at hand too (BL-7608, `RewindableStandardInputUploadStream`);
  a pipe, a terminal, a socket or an empty file is not, so its head goes alone if the read pends.
