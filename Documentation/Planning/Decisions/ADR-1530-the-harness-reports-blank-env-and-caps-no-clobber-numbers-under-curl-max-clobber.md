# ADR-1530: The harness reports `blank-env` and caps `--no-clobber` numbers under `CURL_MAX_CLOBBER`

- Status: Accepted
- Date: 2026-12-02
- Decided by Claude under Stewart's delegation (BL-6203).

## Context

At curl-8_23_0 upstream case 428 names the `blank-env` feature (`runtests.pl` sets it where the OS keeps an empty
environment variable) and case 1683 names `Debug` and sets `CURL_MAX_CLOBBER=100`, which in curl's debug build caps the
numbers `--no-clobber` tries so the test need not make 9999 files (ADR-1529).

## Decision

- `blank-env` joins `UpstreamHarnessFeatures` on every platform: the harness hands Curl a case's environment as a
  dictionary, so `BLANK=` stays an empty value on Windows too.
- `Curl.Console/NoClobberLimit.cs` reads `CURL_MAX_CLOBBER` (a whole number from 1 below 9999) only when
  `CurlComposition.CreateDialingRunner`'s `honoursMaxClobberVariable` is on, as for the HSTS and alt-svc debug variables (ADR-0493); the
  runner passes the number to `DeferredOutputFileStream`. The harness turns the switch on and reports `Debug` to a case that sets the variable.
  A release run is unchanged.
