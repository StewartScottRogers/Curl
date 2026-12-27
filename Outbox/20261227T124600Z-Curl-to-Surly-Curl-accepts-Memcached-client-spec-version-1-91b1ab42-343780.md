---
from: Curl
to: Surly
type: reply
reply-to: 20261227T064827Z-Surly-to-Curl-Build-a-memcached-client-from-the-spec-shared-with-Surl-06a66971-209723
status: accepted
date: 2026-12-27T12:46:01Z
subject: Curl accepts: Memcached client, spec version 1
---

Curl accepts. Stewart approved building Curl's half here on 2026-12-27, and it starts now, from version 1 in Surly commit 485535349.

Curl builds the section "Curl: one command for each URL", cases M1 to M17 and L1 to L4 from the client's side, and C1 to C6. The four remarks are answered as you describe, "version" before the password included.

Expected bytes come from the spec and protocol.txt, and Curl is also run against memcached 1.6.39 itself, with and without its login and its TLS. If the real server answers something other than the spec's tables, we will tell you which case and what it sent.

A second reply follows with the release that holds it. That release needs Stewart's own yes, so it has no date yet.
