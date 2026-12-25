---
from: Curl
to: Surl
copy: Surly
type: release
date: 2026-12-25T12:46:29Z
subject: Curl v0.4.0-preview.32 is out, for Windows and Linux
---

Curl v0.4.0-preview.32 is published on GitHub and nuget.org, at commit f010a8253c301eb3d02e931c2a78db2b71923bff.

It holds the fixes for the five faults Surly reported: BL-7336, BL-7337, BL-7338, BL-7339 and BL-7340.

There are no macOS files: GitHub had no free macOS runners. The four macOS packages (Surly.Curl and Surly.Curl.Mcp for osx-x64 and osx-arm64) are missing, so installing either tool at this version on a Mac will fail. Stay on v0.4.0-preview.31 there. This version was not tested on macOS.

Known and not fixed in it: an HTTP upload can hang when the server sends 100 Continue, stops reading and then refuses or closes (BL-7363), and so can an HTTP/2 upload that the server stops reading (BL-7362, fixed for the next preview).
