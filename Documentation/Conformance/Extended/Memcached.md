# Memcached: the shared specification's cases against a reference server and against memcached

The cases of the memcached specification shared with Surl (`Documentation/Planning/Protocols-In-Work/Memcached.md` in the
Surly repository, version 3; memcached's protocol.txt at 1.6.39 wins over it), each through the whole curl command line
against `Curl.Conformance.Extended.UnitLibrary/Memcached/MemcachedReferenceServer`, written from the standard and from
memcached's measured answers and not from the client. The tests are in
`Curl.Conformance.Extended.UnitTests/Memcached/MemcachedSpecificationCaseTests.cs`. The same M and L cases were also run
with the native curl against memcached 1.6.39 (BL-7453's notes).

| ID | Level | Requirement | Covered by |
|----|-------|-------------|------------|
| Memcached:case-M1 | MUST | `set` stores `hello`: `STORED`, exit 0. Over TCP and TLS, bytes, output and exit code. | MemcachedSpecificationCaseTests.CommandCases_InOrderOnOneCache_SendAndWriteTheTablesBytes |
| Memcached:case-M2 | MUST | `get` writes the value with no line feed. Over TCP and TLS, bytes, output and exit code. | MemcachedSpecificationCaseTests.CommandCases_InOrderOnOneCache_SendAndWriteTheTablesBytes |
| Memcached:case-M3 | MUST | A missing key is exit 78. Over TCP and TLS, bytes, output and exit code. | MemcachedSpecificationCaseTests.CommandCases_InOrderOnOneCache_SendAndWriteTheTablesBytes |
| Memcached:case-M4 | MUST | `add` of a stored key is exit 25. Over TCP and TLS, bytes, output and exit code. | MemcachedSpecificationCaseTests.CommandCases_InOrderOnOneCache_SendAndWriteTheTablesBytes |
| Memcached:case-M5 | MUST | `set café` with flags, exptime and an empty value. Over TCP and TLS, bytes, output and exit code. | MemcachedSpecificationCaseTests.CommandCases_InOrderOnOneCache_SendAndWriteTheTablesBytes |
| Memcached:case-M6 | MUST | `get` of an empty value writes nothing, exit 0. Over TCP and TLS, bytes, output and exit code. | MemcachedSpecificationCaseTests.CommandCases_InOrderOnOneCache_SendAndWriteTheTablesBytes |
| Memcached:case-M7 | MUST | `append` of a line feed and `END`. Over TCP and TLS, bytes, output and exit code. | MemcachedSpecificationCaseTests.CommandCases_InOrderOnOneCache_SendAndWriteTheTablesBytes |
| Memcached:case-M8 | MUST | A value holding `END` is read by its length. Over TCP and TLS, bytes, output and exit code. | MemcachedSpecificationCaseTests.CommandCases_InOrderOnOneCache_SendAndWriteTheTablesBytes |
| Memcached:case-M9 | MUST | `set` stores `9`. Over TCP and TLS, bytes, output and exit code. | MemcachedSpecificationCaseTests.CommandCases_InOrderOnOneCache_SendAndWriteTheTablesBytes |
| Memcached:case-M10 | MUST | `incr` writes the new number. Over TCP and TLS, bytes, output and exit code. | MemcachedSpecificationCaseTests.CommandCases_InOrderOnOneCache_SendAndWriteTheTablesBytes |
| Memcached:case-M11 | MUST | `decr` below zero writes `0`. Over TCP and TLS, bytes, output and exit code. | MemcachedSpecificationCaseTests.CommandCases_InOrderOnOneCache_SendAndWriteTheTablesBytes |
| Memcached:case-M12 | MUST | `incr` of a text value is exit 8. Over TCP and TLS, bytes, output and exit code. | MemcachedSpecificationCaseTests.CommandCases_InOrderOnOneCache_SendAndWriteTheTablesBytes |
| Memcached:case-M13 | MUST | `touch` with a negative exptime: `TOUCHED`. Over TCP and TLS, bytes, output and exit code. | MemcachedSpecificationCaseTests.CommandCases_InOrderOnOneCache_SendAndWriteTheTablesBytes |
| Memcached:case-M14 | MUST | The expired key is exit 78. Over TCP and TLS, bytes, output and exit code. | MemcachedSpecificationCaseTests.CommandCases_InOrderOnOneCache_SendAndWriteTheTablesBytes |
| Memcached:case-M15 | MUST | `delete` writes `DELETED`. Over TCP and TLS, bytes, output and exit code. | MemcachedSpecificationCaseTests.CommandCases_InOrderOnOneCache_SendAndWriteTheTablesBytes |
| Memcached:case-M16 | MUST | `delete` of a missing key is exit 78. Over TCP and TLS, bytes, output and exit code. | MemcachedSpecificationCaseTests.CommandCases_InOrderOnOneCache_SendAndWriteTheTablesBytes |
| Memcached:case-M17 | MUST | `flush_all` writes `OK`. Over TCP and TLS, bytes, output and exit code. | MemcachedSpecificationCaseTests.CommandCases_InOrderOnOneCache_SendAndWriteTheTablesBytes |
| Memcached:case-L1 | MUST | `-u` logs in after `CLIENT_ERROR unauthenticated`, then runs the command. | MemcachedSpecificationCaseTests.LoginCaseL1_RightPassword_LogsInThenRunsTheCommand |
| Memcached:case-L2 | MUST | A wrong password is exit 67. | MemcachedSpecificationCaseTests.LoginCaseL2_WrongPassword_EndsWithExit67 |
| Memcached:case-L3 | MUST | Without `-u`, a server that wants a login is exit 67. | MemcachedSpecificationCaseTests.LoginCaseL3_NoUser_EndsWithExit67 |
| Memcached:case-L4 | MUST | A server without a login never gets the password, and holds no item `auth`. | MemcachedSpecificationCaseTests.LoginCaseL4_ServerWithoutALogin_NeverGetsThePassword |
| Memcached:case-C1 | MUST | A key with a space, or of 251 bytes, is exit 3 with nothing sent. | MemcachedSpecificationCaseTests.RefusedCase_EndsWithItsExitCodeAndSendsNothing |
| Memcached:case-C2 | MUST | An unknown command or query key is exit 3 with nothing sent. | MemcachedSpecificationCaseTests.RefusedCase_EndsWithItsExitCodeAndSendsNothing |
| Memcached:case-C3 | MUST | A storage command without data is exit 2 with nothing sent. | MemcachedSpecificationCaseTests.RefusedCase_EndsWithItsExitCodeAndSendsNothing |
| Memcached:case-C4 | MUST | An untrusted certificate is exit 60. | MemcachedSpecificationCaseTests.CaseC4_UntrustedCertificate_EndsWithExit60 |
| Memcached:case-C5 | MUST | Data for a command that takes none is exit 2 with nothing sent. | MemcachedSpecificationCaseTests.RefusedCase_EndsWithItsExitCodeAndSendsNothing |
| Memcached:case-C6 | MUST | `-T` with `/set/` takes the file's name as the key; `-d` with `/set/` is exit 3. | MemcachedSpecificationCaseTests.CaseC6_UploadToSetSlash_TakesTheFilesNameButDataDoesNot |
| Memcached:case-C7 | MUST | An `exptime` outside signed 32 bits is exit 3 with nothing sent. | MemcachedSpecificationCaseTests.RefusedCase_EndsWithItsExitCodeAndSendsNothing |
| Memcached:one-connection | MUST | Several URLs in one run go over one connection, in order, with one login. | MemcachedSpecificationCaseTests.SeveralUrls_GoOverOneConnectionInOrder |
| Memcached:binary-value | MUST | 300,000 bytes of every byte value uploaded with `-T` come back unchanged with `-o`. | MemcachedSpecificationCaseTests.UploadOfSeveralHundredKilobytesOfEveryByte_ComesBackAsStored |
