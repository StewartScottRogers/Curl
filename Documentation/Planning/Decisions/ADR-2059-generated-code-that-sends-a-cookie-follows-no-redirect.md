# ADR-2059: Generated code that sends a cookie follows no redirect

- Status: Accepted
- Date: 2027-01-01
- Decided by Claude under Stewart's delegation (BL-7729, fitness finding EXT-356)

## Context

Under `-L`, curl sends the `Cookie` field of `-b name=value` or `-H` only to the scheme, host and port it was given for. The code
`--csharp` and `--powershell` write put that field on the request and let the client follow redirects. `HttpClient` and
`Invoke-RestMethod` drop `Authorization` on a redirect but send `Cookie` wherever it leads, so the program gave a user's cookie to
a host curl would not.

## Decision

Code that sends a `Cookie` field follows no redirect, and a "Left out" comment says why: `AllowAutoRedirect = false` in C#,
`-MaximumRedirection 0` in PowerShell. The requests of a C# program share one handler, so a cookie on any of them is enough. Code
without a cookie follows redirects as before. `--location-trusted` changes nothing: the code already says it does not reproduce it.

## Rejected

- **A `CookieContainer` or `WebRequestSession`.** Both choose by host and not by port or, for a cookie not marked secure, by
  scheme, so the cookie would still reach places curl keeps it from. They also send back what the server sets, which curl does not
  do for `-b name=value`, and refuse some cookie text curl sends as given.
- **A redirect loop in the generated code.** It would have to repeat curl's rules for the method, the body and the fields of each
  hop, far more code than the one request the file is meant to show.
