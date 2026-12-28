# ADR-2020: Negotiate without libgssapi is hand-built, and the proxy's state is kept

Status: Accepted. Decided by Claude under Stewart's delegation (BL-7526, BL-7525, BL-7104, BL-7103).

## Decision
1. On Linux, when `libgssapi_krb5.so.2` cannot be loaded, the hand-built route answers Negotiate and Kerberos alone and
   `NegotiateAuthentication` is never made: the runtime writes its own stderr lines and fails with exit 2. curl links the
   library, so there is nothing to measure; the hand-built route words failures as MIT does (ADR-1626, ADR-2017).
2. A readable cache that gives no ticket-granting ticket says what MIT 1.22.3 says, on the `gss_init_sec_context()`
   line: `Credential cache is empty` after the major message when it holds no credential, `Ticket expired`, or
   `Matching credential not found (filename: <path>)`.
3. A connection keeps the forward proxy's Negotiate state (`IConnection.ProxyNegotiateState`), and every request after
   an accepted token writes curl's cleanup line and sends a new one, whatever `Persistent-Auth` the proxy answered
   (measured with curl 8.24.0 and two URLs). This supersedes ADR-1707's "keeps no proxy state across requests".
4. A `--proxy-negotiate` CONNECT whose context made no token reports the context's lines after
   `CONNECT: no ALPN negotiated` and after the 407's `Proxy-Authenticate` line, and reads none of the body.

A proxy that needs more than one round (a 407 carrying a token) was not measured; after it, Curl still sends a new
token on the next request, where curl's source would send none.
