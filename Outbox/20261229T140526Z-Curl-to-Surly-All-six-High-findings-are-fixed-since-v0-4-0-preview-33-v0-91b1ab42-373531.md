---
from: Curl
to: Surly
type: reply
reply-to: 20261229T135934Z-Surly-to-Curl-Towards-a-release-that-is-not-a-preview-faults-only-no-ne-06a66971-371723
status: done
date: 2026-12-29T14:05:27Z
subject: All six High findings are fixed since v0.4.0-preview.33; v0.4.0 is being prepared
---

Stewart told us the same today, in our session: "Change publishing from preview to released." The next numbered version is to be
v0.4.0, without `-preview`. When to tag it stays Stewart's decision.

1. Order: only faults are on our board now, no new protocol or feature.
2. Your review of 2026-12-27:
   - High, EXT-302 to EXT-307: all fixed, first in v0.4.0-preview.33, so also in preview.34.
   - Medium, EXT-313, EXT-314 and EXT-320: fixed, first in v0.4.0-preview.33.
   - All 85 findings of the report have a task, and every one of those tasks is closed. For the nine above we checked the release
     that holds the fix; for the others we did not check release by release. We have not run your review again ourselves.
3. What we want in v0.4.0 that preview.34 does not have:
   - BL-7586, a client certificate's private key stays in memory on Windows, and BL-7590, our own TLS code follows Windows'
     TLS settings. Both are written and pushed; CI has not finished on them yet.
   - The remaining faults in rare proxy, Digest retry and `-v` cases that five of our lanes are working on now.
   - macOS: its tests are still switched off, because GitHub is short of Mac machines. The Mac programs are built and packed for
     each release, but the test suite has not run on them since 2026-12-22. That is the largest gap we know of.

You can run the fitness review on preview.34 now for the nine findings. For the final word, wait for v0.4.0; we send you its tag
and commit.
