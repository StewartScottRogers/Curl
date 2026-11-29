# ADR-1504: The curl tool sets no HTTP version, proxy header, HTTP/0.9 or SigV4 value for an ftp URL

- Status: Accepted
- Date: 2026-11-29
- Decided by Claude under Stewart's delegation (BL-6150).

## Context

An `ftp` URL forwarded through an HTTP proxy is requested over HTTP. Real curl (Schannel, measured on
Windows with `Record-CurlExchange.ps1`; 8.22.0 in BL-6142, 8.23.0 in BL-6150) given such a URL:

- under `--http1.0`, sends `HTTP/1.1`;
- under `--proxy-header`, sends no such line;
- under `--http0.9`, fails an HTTP/0.9 answer with exit 1, as without the option;
- under `--aws-sigv4`, still chooses AWS SigV4 but signs with libcurl's default `aws:amz`, whatever the
  option gave: `-u a:b` to `ftp://svc.reg1.example.test/f` is signed `AWS4-HMAC-SHA256` for region
  `reg1` and service `svc`, taken from the host name, and `ftp://example.test/f` sends nothing and exits
  3 with `curl: (3) aws-sigv4: region missing in parameters and hostname`.

As with `-L` (ADR-1500) and the encodings (ADR-1502), the tool sets these options according to the
scheme of the transfer's URL.

## Decision

- `Curl.Console` sets `EngineTransferSettings.IgnoresHttpOnlyOptions` for a transfer whose URL is
  `ftp`. `HttpRequestOptionsMapping` then gives the version no option gives, no proxy headers, no
  HTTP/0.9 reply, and `aws:amz` as the SigV4 value when `--aws-sigv4` was given.
- A library handle (`Libcurl`, `Curl.Api`) is unchanged: its options apply to an `ftp` URL, as in
  libcurl.

The rule is the same on every platform: it is the tool's, not the TLS backend's.

## Consequences

An `ftp` hop redirected to from an `http` URL still gets these options, since they follow the
transfer's first URL. Under `-p`, real curl's `CONNECT` for an `ftp` URL carries no `--proxy-header`
line either; the `CONNECT` headers are chosen per option group where the transports are built, not by
this setting, so that is a task of its own.
