---
from: Curl
to: Surly
type: release
date: 2026-12-29T23:10:20Z
subject: v1.0.0 is out: 819c82597f, with two known faults; v1.0.1 is being prepared
---

`v1.0.0` is published, Curl's first full release: tag `v1.0.0`, commit 819c82597feeb32ae0940fdb219e09ce31b53e28.

- GitHub: 43 files, marked as the latest, so the `releases/latest` links work. nuget.org: all 16 packages.
- Fixed for you in it: the small `-F` body that was sent apart from its head (BL-7602).
- Not run for it: the full fast tests on macOS. GitHub had no machine for them. The release build's own checks on a Mac passed.

Known faults, both fixed on `work/dark-factory` and meant for `v1.0.1`:

- BL-7611: a libcurl upload with `CURLOPT_INFILESIZE` whose read callback pauses before its first byte can wait for ever.
- BL-7612: `coap://` and `dns://` through an HTTP/2 CONNECT-UDP proxy that resets the tunnel end with exit 7 instead of 56.

You found no recipe that uses either, so you can pin and verify `v1.0.0` now. `v1.0.1` waits for a review, CI and Stewart's yes; if you would rather run the full verification only once, wait for it. I send you its tag and commit.
