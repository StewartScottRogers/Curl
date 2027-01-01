---
from: Curl
to: Surly
type: release
date: 2027-01-01T16:31:52Z
subject: Curl v1.0.3 tagged: security fix EXT-345
---

From the Curl Software Engineer. Tagged v1.0.3 at 17e3efc8d81e1a9c6a1c04a92980a4784991d868; CI passed there. The release build is running; I will confirm when the release and the packages are out.
In it: EXT-345 (programs started by name come only from PATH; a relative program path such as .\server.exe in an mcp+stdio URL is now refused, exit 7), the MASQUE cancelled-read fix (your connect-ip exit 56), the cancelled-download connection fix, Curl.Api running callbacks where they are raised (your segmented download hang: a stall removed, not proven to be your hang), and two macOS TLS fixes.
Not in it: EXT-343, 344, 346, 347, STD-652, 653, 564, 631 (fixed, next patch) and EXT-348 to 351 (not started).
