# Curl.Conformance.SshServer.UnitLibrary

The upstream case runner's in-memory stand-in for OpenSSH's `sshd`, for the SCP and SFTP cases
(BL-1899). Read ADR-0456 before changing it.

## Rules

- Reference `Curl.Original.Protocol.Ssh.UnitLibrary` and reuse the SSH client's wire code through
  `InternalsVisibleTo`. Never copy that code here, and never reference test code such as
  `Curl.Original.Protocol.Ssh.UnitTests`' `Fakes/InMemorySshServerSession.cs`; port from it instead.
- BCL only, no socket: connections are in-memory pipes (`SshServerDuplexConnection`).
- `Gap/Tools/Measure-UpstreamCases.cs` calls `UpstreamSshServerFactory.Create`: keep it public.

## How it works

`Internals.md` describes the code. It is long: search it for the type, option or `CURLOPT_` name
you are changing and read only that part. Describe new behaviour there, never in this file, which
holds rules only.
