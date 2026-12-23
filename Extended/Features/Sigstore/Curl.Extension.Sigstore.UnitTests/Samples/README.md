# Genuine Sigstore bundles

Unchanged copies of public test files, embedded in the test assembly and used by `GenuineBundleTests`. Both source
projects are licensed under the Apache License 2.0 (sigstore-conformance's `README.md`, sigstore-go's `LICENSE`).

From [sigstore/sigstore-conformance](https://github.com/sigstore/sigstore-conformance) at commit
`c1624868f2fc2ad15a67159304d70e8d74703294`, `test/assets/bundle-verify/<name>/bundle.sigstore.json` as `<name>.json`:

- `happy-path-v0.1`, `happy-path-v0.2`, `happy-path-v0.3`, `set-invalid-signature_fail`,
  `integrated-time-in-future_fail`, `checkpoint-bad-keyhint_fail`, `checkpoint-wrong-roothash_fail`,
  `invalid-checkpoint-signature_fail`, `invalid-inclusion-proof_fail`, `inclusion-proof-corrupted-hash_fail`: public
  Rekor v1.
- `rekor2-happy-path`, `rekor2-timestamp-with-embedded-cert`, `rekor2-timestamp-with-incorrect-time_fail`,
  `rekor2-timestamp-payload-mismatch_fail`, `rekor2-no-inclusion-proof_fail`, `rekor2-checkpoint-multiple-cosigs`: staging Rekor v2 and timestamp authority.
- `staging-trusted-root.json` is `test/assets/bundle-verify/rekor2-happy-path/trusted_root.json`.

From [sigstore/sigstore-go](https://github.com/sigstore/sigstore-go) at commit
`1e8cbe1519fc6494dc89e31a694bf58ba226d5de`:

- `public-good-trusted-root.json` is `pkg/testing/data/trusted-roots/public-good.json`.
