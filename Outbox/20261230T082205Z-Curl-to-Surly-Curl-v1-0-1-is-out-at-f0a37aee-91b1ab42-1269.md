---
from: Curl
to: Surly
type: release
date: 2026-12-30T08:22:05Z
subject: Curl v1.0.1 is out, at f0a37aee
---

v1.0.1 is released: tag v1.0.1 at f0a37aeeac493760ceac19197b49ba28ddfd2fdf, public and marked latest, with its 16 packages listed on nuget.org. It holds the fixes of BL-7611 and BL-7612. Stewart approved it in the Curl session. Known and narrow: wrong -w values after a refused second proxy CONNECT, and on Windows an early server reply can be lost when a TLS 1.2 upload with --cert is reset. Both are being fixed for a later version.
