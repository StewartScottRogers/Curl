---
id: BL-7463
title: Fix fitness finding EXT-303: --sigstore-bundle with -C passes a file that does not match
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/Sigstore/Curl.Extension.Sigstore.UnitLibrary/SigstoreTransferHook.cs, Extended/Features/Sigstore/Curl.Extension.Sigstore.UnitLibrary/SigstoreExtension.cs, Extended/Features/Sigstore/Curl.Extension.Sigstore.UnitTests/SigstoreTransferHookTests.cs, Extended/Composition/Curl.Extension.Composition.UnitLibrary/ExtensionTransferHookCatalogue.cs, Extended/Composition/Curl.Extension.Composition.UnitTests/BodyVerificationHookOrderTests.cs, Documentation/Planning/Decisions/ADR-2004-a-download-verifier-judges-the-whole-file-and-dane-asks-its-resolver-through-the-proxy.md]
requirement: none
created: 2026-12-27
completed: 2026-12-27
---
# BL-7463 — Fix fitness finding EXT-303: --sigstore-bundle with -C passes a file that does not match

## Goal

EXT-303 from the outside fitness review of 2026-12-27T1135 no longer reproduce: Curl behaves as each acceptance check states.

## Context

From the outside fitness review of 2026-12-27T1135 (https://github.com/StewartScottRogers/Surly/blob/5925683054e5d7a06298bad8788d767ca3562360/DockerServerTests/reports/Curl-Fitness-Review-2026-12-27T1135.md), run against commit `0de3079344` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Stewart asked for its findings to be filed and worked, as Surly's message of 2026-12-27 says. STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Schannel-only text was judged against Windows' own curl 8.23.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Conformance/Known-Upstream-Curl-Defects.md` instead (ADR-1611). EXT- findings are judged against their specification, not against curl.

Check first that it still reproduces on the current branch, which has fixes the reviewed build lacks. `P` and `U` stand for a free local port and a server's URL. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit. Test only against servers on this computer.

The findings, verbatim:

### EXT-303 [High] (new): `--sigstore-bundle` with `-C` verifies only the bytes received, so a file that does not match the bundle passes with exit 0

- Confidence: Confirmed
- Protocol/area: `--sigstore-bundle`, resume (`-C -`, `-C <n>`)
- Repro: make a valid bundle for the 12 bytes `body-from-W1` with a managed key and a local trusted root (Python with `cryptography`):
  ```
  import json,base64,hashlib,time
  from cryptography.hazmat.primitives.asymmetric import ec
  from cryptography.hazmat.primitives import hashes,serialization as S
  b=lambda x:base64.b64encode(x).decode()
  k=ec.generate_private_key(ec.SECP256R1()); lk=ec.generate_private_key(ec.SECP256R1())
  pem=k.public_key().public_bytes(S.Encoding.PEM,S.PublicFormat.SubjectPublicKeyInfo); open('sk.pub','wb').write(pem)
  der=lk.public_key().public_bytes(S.Encoding.DER,S.PublicFormat.SubjectPublicKeyInfo); lid=hashlib.sha256(der).digest()
  data=b'body-from-W1'; h=hashlib.sha256(data); sig=k.sign(data,ec.ECDSA(hashes.SHA256()))
  body=json.dumps({"apiVersion":"0.0.1","kind":"hashedrekord","spec":{"data":{"hash":{"algorithm":"sha256","value":h.hexdigest()}},"signature":{"content":b(sig),"publicKey":{"content":b(pem)}}}},separators=(',',':')).encode()
  t=int(time.time())-60
  setp=json.dumps({"body":b(body),"integratedTime":t,"logID":lid.hex(),"logIndex":1},separators=(',',':'),sort_keys=True).encode()
  entry={"logIndex":"1","logId":{"keyId":b(lid)},"kindVersion":{"kind":"hashedrekord","version":"0.0.1"},"integratedTime":str(t),"inclusionPromise":{"signedEntryTimestamp":b(lk.sign(setp,ec.ECDSA(hashes.SHA256())))},"canonicalizedBody":b(body)}
  json.dump({"mediaType":"application/vnd.dev.sigstore.bundle+json;version=0.1","verificationMaterial":{"publicKey":{"hint":"x"},"tlogEntries":[entry]},"messageSignature":{"messageDigest":{"algorithm":"SHA2_256","digest":b(h.digest())},"signature":b(sig)}},open('bundle.json','w'))
  json.dump({"mediaType":"application/vnd.dev.sigstore.trustedroot+json;version=0.1","tlogs":[{"baseUrl":"http://x","hashAlgorithm":"SHA2_256","publicKey":{"rawBytes":b(der),"keyDetails":"PKIX_ECDSA_P256_SHA_256","validFor":{"start":"2020-01-01T00:00:00Z"}},"logId":{"keyId":b(lid)}}],"certificateAuthorities":[],"ctlogs":[],"timestampAuthorities":[]},open('tr.json','w'))
  ```
  Server on 27306 that answers a Range request with 206 and the whole artifact labelled as the requested offset:
  ```
  import re
  from http.server import BaseHTTPRequestHandler,ThreadingHTTPServer
  D=b'body-from-W1'
  class H(BaseHTTPRequestHandler):
      protocol_version='HTTP/1.1'
      def do_GET(s):
          r=s.headers.get('Range')
          if r:
              a=int(re.match(r'bytes=(\d*)',r)[1] or 0); s.send_response(206); s.send_header('Content-Range','bytes %d-%d/%d'%(a,a+len(D)-1,a+len(D)))
          else: s.send_response(200)
          s.send_header('Content-Length',str(len(D))); s.end_headers(); s.wfile.write(D)
  ThreadingHTTPServer(('127.0.0.1',27306),H).serve_forever()
  ```
  `printf 'EVIL!' > o; curl --sigstore-bundle bundle.json --sigstore-key sk.pub --sigstore-trusted-root tr.json -C - -o o http://127.0.0.1:27306/x; echo $?; cat o`
- Expected: a non-zero exit, because `o` does not have the signed digest. Either the whole resulting file is verified, or `-C` is refused with exit 2 as `--checksum` does: `--checksum cannot verify a resumed download (-C): the hook hashes only the bytes received, not the file prefix the digest also covers`. Help: sigstore "Verifies a download against a Sigstore bundle ... before writing it".
- Actual: exit 0, no message; `o` is `EVIL!body-from-W1`. Same with `-C 5`, and with `-C 5 ... >> o`. A server that sent a bad first part can complete it on resume with the genuine artifact. With an honest server a resume fails every time (exit 60, "digest is not the bundle's message digest"), because only the tail is hashed.
- Likely location: `Curl.Extension.Sigstore.UnitLibrary/SigstoreTransferHook.cs`, `VerifiedTransferAsync` (buffers only what `next` writes; no `-C` refusal).
- Acceptance check: the repro exits non-zero and nothing is reported as verified (exit 2 naming `-C`, or exit 60).

The `touches` above are the review's likely source files, or the nearest match where it named none; widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] EXT-303's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]`.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

- Done in 5497660bf2, session lane 6, 2026-12-27; ADR-2004. The repro (bundle, key and server rebuilt in PowerShell and C#) still gave exit 0.
- `--sigstore-bundle` with `-C` past offset 0 is refused with exit 2 before anything is sent, as `--checksum` refuses it: the hook sees the
  bytes received and not the file. `-C -`, `-C 5`, `-C 5 ... >> o` and `--retry` with `-C -` all end so, on Windows and Linux, and leave the file as it was.
  `-C -` with no file starts at offset 0 and is verified.
- A second way round was found and closed: `--segments` ran outside both verifiers, so a server answering each range with the whole
  signed file had every segment pass and the joined file differ, exit 0, also with `--checksum`. Both verifiers now run outside it (exit 60 and 61).
- Checked and sound: `-r` (what is written is what is verified), `--no-clobber`, `--remove-on-error`, a new download over an old file. A plain
  shell `>> o` without `-C` cannot be seen. `--mldsa-verify` judges certificates only, and `--content-digest` judges each
  response's own content (RFC 9530), so neither has this hole. A `--cache-dir` hit is BL-7464.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: fc2bfd9e 1f86c427 722cb6df c271975f 5b435bc9.
- 2026-12-27: Doing -> Done. CI run 52189157662 passed
