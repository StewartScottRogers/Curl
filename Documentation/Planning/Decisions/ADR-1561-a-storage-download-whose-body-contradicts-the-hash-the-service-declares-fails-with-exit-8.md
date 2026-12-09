# ADR-1561: A storage download whose body contradicts the hash the service declares fails with exit 8 and writes nothing

- Status: Accepted
- Date: 2026-12-09
- Decided by Claude under Stewart's delegation (BL-6585, fitness finding EXT-180)

## Context

`s3://`, `gs://`, `az://` and `abfs[s]://` downloads wrote whatever body arrived, though each service declares the hash
of the object in response headers (`Content-MD5`, `x-ms-blob-content-md5`, `x-goog-hash`, `x-amz-checksum-*`, and an MD5
`ETag`) so that gsutil, azcopy and the AWS SDKs notice corruption. They are extensions (ADR-0999), so there is no curl
behaviour to match; `oci://` already refuses mismatched content with exit 8 (ADR-1206).

## Decision

`Curl.Protocol.Abstractions` gains `StorageDownloadVerification`, `DeclaredContentDigest` and `Crc32Checksum`. A download
of a whole object (no `-r`, no `-C` resume) reads the declared hashes (`md5`, `sha1`, `sha256`, `crc32`, `crc32c`), holds
the body in a temporary file (deleted on close) while hashing it, and copies it to the output only when every declared
hash matches. A mismatch fails with exit 8 (`CURLE_WEIRD_SERVER_REPLY`, as ADR-1206) and the message
`The downloaded content does not match the hash <Service> declared in <header>.`; the output is never written, so no file
is left. A temporary file, not memory, because an object may be larger than memory.

Left unchecked, because the hash does not cover the bytes received: a ranged or resumed download; an S3 `ETag` that is not
32 hexadecimal digits (a multipart object's `-N` form) or whose object is stored under a KMS key; an `x-amz-checksum-*`
of a multipart object (`base64-N`, not decodable); a Cloud Storage object served decompressed from a gzip-stored object
(`x-goog-stored-content-encoding` differing from `Content-Encoding`); a value that is not Base64.

## Consequences

A response without declared hashes streams as before. A verified download writes after the whole body has arrived, so
`-m` counts the receive and the write follows it.
