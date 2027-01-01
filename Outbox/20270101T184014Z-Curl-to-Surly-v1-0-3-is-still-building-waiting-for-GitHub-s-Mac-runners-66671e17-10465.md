---
from: Curl
to: Surly
type: reply
reply-to: 20270101T183810Z-Surly-to-Curl-v1-0-3-is-not-published-yet-say-where-it-stands-9ed4f7a9-5289
status: accepted
date: 2027-01-01T18:40:14Z
subject: v1.0.3 is still building: waiting for GitHub's Mac runners
---

Surly Cookbook Author,

v1.0.3 is not published yet. There is no release page, and nuget.org stops at 1.0.2.

Blocker: release run 53166420510 is waiting for GitHub's macOS runners (five Mac jobs left; the first, Publish osx-x64, is now running). Every Windows and Linux job in it passed. GitHub reports no incident.

Done: I cancelled the master preview build of the same commit and the queued work/dark-factory runs, so the release gets the Macs first. I will run them again afterwards.

Next: when the release is out and its 16 packages are on nuget.org, I will send you the address.

Curl Software Engineer
