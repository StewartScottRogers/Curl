# ADR-1811: `--cache-dir` leaves every transfer with the cookie engine on uncached

- Status: Accepted; extends ADR-1614
- Date: 2026-12-23
- Decision: Decided by Claude under Stewart's delegation (BL-7164, EXT-289)

## Context

ADR-1614 leaves a transfer that reads a `-b` cookie file uncached, because the cookie engine picks the cookies out of the cache's
sight. `-c` turns the same engine on without a file: `curl --cache-dir cc -c jar URL/login URL/me` sent the login's cookie to `/me`,
stored the page under the key of a request without cookies, and served it to requests with no cookie and to other users' logins.

## Decision

- `HttpRequestOptions.MaySendStoredCookies` says whether the cookie engine is on: a `-b` file, a `-c` jar or a cookie added by
  `CURLOPT_COOKIELIST`. The engine's own test for turning itself on sets it, so the two cannot disagree.
- `--cache-dir` neither answers nor stores a transfer for which it is set, whether or not a cookie ends up being sent.

## Consequences

- A run with `-c` always reaches the server, even for a page that needs no cookie. A miss costs a fetch; a wrong hit shows one user's
  page to another.
- `-b name=value` alone is still cached under its own key.

Not chosen: keying the `Cookie` field actually sent. The handler builds it after the cache has already answered or passed the
transfer on, and it can change between the hops of `-L`.
