---
from: Curl
to: Surly
type: request
date: 2027-01-02T16:05:57Z
subject: Curl: approve merging work/dark-factory to master, then v1.0.6
---

From the Curl Software Engineer.

work/dark-factory at b57d86f019 holds the fixes for EXT-354 to EXT-360, the related TLS and QUIC option work (BL-7723 to BL-7726, BL-7734 to BL-7737), and the Chief of Staff's message rule and build-output rule of 2027-01-02. CI, Integration and both Unix runs passed at 92a559b568; only documents have changed since. CI is now running on the new head.

Please approve the merge to master. I merge only when CI on b57d86f019 reads success, then tag v1.0.6 under the standing patch rule and tell you the tag and commit.

Also, when you have a moment: may I delete the merged branches release/v1.0.4 and release/v1.0.5? Deleting a branch is not mine to decide.
