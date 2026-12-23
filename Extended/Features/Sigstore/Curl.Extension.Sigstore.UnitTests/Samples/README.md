# Genuine Sigstore bundles

Unchanged copies of public test files, embedded in the test assembly and used by `GenuineBundleTests`. Both source
projects are licensed under the Apache License 2.0 (sigstore-conformance's `README.md`, root-signing's `LICENSE`).

From [sigstore/sigstore-conformance](https://github.com/sigstore/sigstore-conformance) at commit
`c1624868f2fc2ad15a67159304d70e8d74703294`, `test/assets/bundle-verify/<name>/bundle.sigstore.json` as `<name>.json`:

- `happy-path-v0.1`, `happy-path-v0.2`, `happy-path-v0.3`, `set-invalid-signature_fail`,
  `integrated-time-in-future_fail`, `checkpoint-bad-keyhint_fail`, `checkpoint-wrong-roothash_fail`,
  `invalid-checkpoint-signature_fail`, `invalid-inclusion-proof_fail`, `inclusion-proof-corrupted-hash_fail`,
  `bundle-with-root-cert_fail`, `happy-path-v0.3-ephemeral-ecdsa-p384`, `happy-path-intoto-in-dsse-v3`,
  `dsse-mismatch-envelope_fail`, `dsse-mismatch-sig_fail`, `dsse-invalid-sig_fail`, `invalid-ct-key_fail`: public Rekor v1.
- `invalid-ct-key-trusted-root.json` is the `trusted_root.json` of `invalid-ct-key_fail`: public but for its certificate
  transparency logs, which are the staging ones.
- `bundle-with-sct-with-extensions`: Rekor v2, Fulcio and certificate transparency log of their own, trusted by
  `sct-with-extensions-trusted-root.json`, its `trusted_root.json`.
- `intoto-with-custom-trust-root` and `intoto-tsa-timestamp-outside-cert-validity_fail` (their artifact is `d.txt`), `dsse-sha256-subject-ephemeral-p384-key`: Rekor v1 logs of
  their own, trusted by `intoto-trusted-root.json` and `local-p384-log-trusted-root.json`, their `trusted_root.json`.
- `rekor2-happy-path`, `rekor2-timestamp-with-embedded-cert`, `rekor2-timestamp-with-incorrect-time_fail`,
  `rekor2-timestamp-payload-mismatch_fail`, `rekor2-no-inclusion-proof_fail`, `rekor2-checkpoint-multiple-cosigs`,
  `rekor2-dsse-happy-path`, `rekor2-ephemeral-ecdsa-p384`: staging Rekor v2 and timestamp authority.
- `rekor2-dsse-trusted-root.json` and `rekor2-p384-trusted-root.json` are the `trusted_root.json` of the last two.
- `staging-trusted-root.json` is `test/assets/bundle-verify/rekor2-happy-path/trusted_root.json`.
- `managed-key-happy-path`, `managed-key-happy-path-ecdsa-p384`, `managed-key-wrong-key_fail`, `managed-key-no-key_fail`,
  `managed-key-timestamp-payload-mismatch_fail`: signed with a managed key, public Rekor v1. `managed-key-and-trusted-root`:
  the same with the logs of `managed-key-trusted-root.json`, its `trusted_root.json`. `<name>.pub` is the `key.pub` of each that has one.

From [sigstore/root-signing](https://github.com/sigstore/root-signing) at commit
`c9bda74ad2221f938f7d2e0295ca3aad2da710a8`:

- `public-good-trusted-root.json` is `targets/trusted_root.json`, the trusted root of the public instance.
