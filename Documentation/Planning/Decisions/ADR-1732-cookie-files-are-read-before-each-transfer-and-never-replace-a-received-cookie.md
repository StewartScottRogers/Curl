# ADR-1732: `-b` files are read before each transfer and never replace a received cookie

Status: Accepted. Decided by Claude under Stewart's delegation (2026-12-22).

Date: 2026-12-22

## Context

The outside fitness review (STD-533, BL-7006) found that `-b file ... --next -b file` replaced a cookie a response had
set with the file's older value. Measured with `Record-CurlExchange.ps1` against curl 8.23.0 (Windows, Schannel), and
read in curl 8.24.0's `lib/cookie.c`:

- curl reads its `-b` files again before every transfer, not once per `--next` group (a file that cannot be opened is
  warned about each time).
- A cookie a response set is "live": a file cookie of the same name, domain, host-only flag and path never replaces it.
  A file cookie still replaces an earlier file cookie.
- A received cookie that arrives expired (`Max-Age=0`) replaces its namesake and stays until the store next removes
  expired cookies: before the next received cookie, when a `Cookie` header is built, when the jar is written, or after a
  file is read. So the file read before the next transfer cannot put the old value back; the one after that can, and so
  can one that follows a `-c` jar write.

## Decision

Match curl. `CookieStore` remembers which cookies a response or `CURLOPT_COOKIELIST` set, refuses a file cookie that
would replace one, and removes expired cookies before storing a received one instead of after. `CookieStore.Cookies`
leaves out a cookie that had expired when the last `Set-Cookie` header was received. `CookieEngine` loads the `-b` files
on every call, once per transfer.
