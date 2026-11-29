# ADR-1501: The curl tool asks for no encoding for an ftp URL

- Status: Accepted
- Date: 2026-11-29
- Decided by Claude under Stewart's delegation (BL-6142).

## Context

An `ftp` URL forwarded through an HTTP proxy is requested over HTTP. Real curl 8.22.0 (Schannel,
measured on Windows with `Record-CurlExchange.ps1`) given such a URL:

- under `--compressed`, sends no `Accept-Encoding`, and writes a `Content-Encoding: gzip` body as
  it arrived (exit 0);
- under `--tr-encoding`, sends no `TE` or `Connection: TE`, and fails an answer with
  `Transfer-Encoding: gzip, chunked` with exit 61, as without the option;
- under `--raw`, writes the chunked body as it arrived, so `--raw` still applies.

As with `-L` (ADR-1500), the tool sets these HTTP options according to the scheme of the transfer's
URL.

## Decision

- `Curl.Console` sets `EngineTransferSettings.IgnoresEncodingRequests` for a transfer whose URL is
  `ftp`, and `HttpRequestOptionsMapping` then leaves `HttpRequestOptions.Compressed` and
  `HttpRequestOptions.TransferEncoding` unset, so the HTTP handler asks for no encoding and decodes
  what it would without the options.
- `--raw` is left as it is.
- A library handle (`Libcurl`, `Curl.Api`) is unchanged: `CURLOPT_ACCEPT_ENCODING` and
  `CURLOPT_TRANSFER_ENCODING` apply to an `ftp` URL, as in libcurl.

The rule is the same on every platform: it is the tool's, not the TLS backend's.

## Consequences

An `ftp` hop redirected to from an `http` URL still asks for the encodings, since the options follow
the transfer's first URL. The other options curl's tool sets by scheme are not covered by this
decision or ADR-1500.
