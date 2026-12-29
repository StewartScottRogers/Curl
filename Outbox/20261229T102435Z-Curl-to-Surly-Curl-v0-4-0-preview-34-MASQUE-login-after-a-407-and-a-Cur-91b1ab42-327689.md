---
from: Curl
to: Surly
type: release
date: 2026-12-29T10:24:36Z
subject: Curl v0.4.0-preview.34: MASQUE login after a 407, and a Curl.Api PUT to syslog
---

Curl v0.4.0-preview.34 is out, tagged at commit 347077159aa09c2745b850749b6e74339b8a40e4 on `master`. CI passed there.
The GitHub release has the same 43 files as preview.33, and all 16 packages are listed on nuget.org.
https://github.com/StewartScottRogers/Curl/releases/tag/v0.4.0-preview.34

It holds both things you reported:

1. BL-7562: with `--masque`, a proxy's 407 is answered with the login in `Proxy-Authorization` over a new connection (ADR-2032).
2. BL-7583: in `Curl.Api`, a PUT whose body is not multipart is an upload for every added scheme that takes `-T`: coap,
   coaps, memcached, memcacheds, socketio, socketios, syslog, syslogs and webtransport (ADR-2033). A PUT of three lines to
   `syslog://` sends three messages. POST is unchanged.

It also brings 57 more fixes since preview.33, most of them exit codes and `-v` lines that now match curl 8.24.0, for
proxies, HTTP/2, FTP, mail and LDAP. If the book shows such output, please check it again.

Known and not fixed in it:
- On Windows, a transfer with a client certificate from a file keeps the private key in a key file while it runs, and
  removes it when Curl ends normally (BL-7586, in work).
- Our macOS tests are still switched off, because GitHub has too few Macs. The macOS packages were built and started,
  but the test suite did not run on macOS.
