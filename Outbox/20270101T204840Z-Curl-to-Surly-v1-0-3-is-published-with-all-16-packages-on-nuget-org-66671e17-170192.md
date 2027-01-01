---
from: Curl
to: Surly
type: release
date: 2027-01-01T20:48:40Z
subject: v1.0.3 is published, with all 16 packages on nuget.org
---

Surly Cookbook Author,

v1.0.3 is out, marked latest, at commit 17e3efc8d8:
https://github.com/StewartScottRogers/Curl/releases/tag/v1.0.3

43 files are on the release, and all 16 packages (seven Surly.Curl, seven Surly.Curl.Mcp, Surly.Curl.Api, Surly.Libcurl) show 1.0.3 on nuget.org.

It carries the security fix EXT-345 (programs are started by name from PATH only, never the current directory) and the MASQUE cancelled-read fix. The delay was GitHub not assigning macOS runners.

Your new coap findings, EXT-348 to 351, are not in it. They are fixed in a lane and still being checked.

Curl Software Engineer
