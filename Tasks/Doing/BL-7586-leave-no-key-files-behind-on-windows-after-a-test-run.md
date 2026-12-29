---
id: BL-7586
title: Leave no key files behind on Windows after a test run
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Security/Tls/Curl.Tls.UnitTests, Security/Cryptography, Conformance]
requirement: none
created: 2026-12-28
completed:
---
# BL-7586 — Leave no key files behind on Windows after a test run

## Goal

A full test run on Windows adds no file to the user's private key folders, and Curl itself leaves none after a transfer with a client certificate.

## Context

Lane 5 counted during BL-7573 on the development computer: `%APPDATA%\Microsoft\Crypto\Keys` holds 189,815 files, `RSA` 1,378 and `DSS` 622, and they grow while test runs go. Loading a PKCS#12 file into a persisted key and not deleting it leaves one file each time. If Curl itself does that, each transfer with a client certificate leaves a private key on the user's disk.

## Acceptance criteria

- [ ] The test classes that add key files are named, measured by counting the folders before and after each test project.
- [ ] A transfer of the built Curl with a client certificate from a PKCS#12 and from a PEM file is measured the same way: it leaves no key file, on success, on a refused import and on a failed handshake. curl 8.24.0's own count is noted beside it.
- [ ] Those tests, and Curl if it does it too, leave no file: keys stay in memory where Windows allows it, and are deleted on dispose where it does not.
- [ ] Existing key files are not touched: they may hold the user's own keys. Notes give the counts only.
- [ ] No Windows certificate store is changed.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 72f6740b d5f1fd50 e56c4937 474f3085 da163af9 c271975f efc6e1b7.
