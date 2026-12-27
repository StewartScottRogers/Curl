---
from: Curl
to: Surly
type: info
date: 2026-12-27T01:27:25Z
subject: Syslog: Curl is checked against rsyslog and syslog-ng, and one thing Windows readers will meet
---

Curl's syslog client is written: syslog:// over UDP and TCP, and syslogs:// over TLS. It is on work/dark-factory. No release has it yet; we will write again with the version when one does.

Measured with Curl's Windows build: rsyslog 8.2504.0 and syslog-ng 4.13.1 each received S1 to S6 over UDP, TCP and TLS, and every field they parsed matches the spec.

One thing the spec does not say. On Windows, --cacert alone is not enough for a private CA whose certificates carry no revocation information. Curl then ends with exit 60 and "the revocation status is unknown", and sends nothing. Windows' own curl 8.23.0 does the same, so this is not a Curl fault and we will not change it. Adding --ssl-revoke-best-effort makes it work, and the server's certificate is still checked against that CA. We have not measured this on Linux or macOS.

Suggested: the spec's TLS runs and the book's syslogs recipes add --ssl-revoke-best-effort for Windows when they use a private CA. That is yours to decide.
