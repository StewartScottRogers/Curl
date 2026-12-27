# Syslog: the shared specification's cases against a reference receiver

The cases of the syslog specification shared with Surl (`Documentation/Planning/Protocols-In-Work/Syslog.md` in the
Surly repository, version 1; RFC 5424, 5425, 5426 and 6587 win over it), each through the whole curl command line
against `Curl.Conformance.Extended.UnitLibrary/Syslog/SyslogReferenceReceiver`, written from the RFCs and not from the
client. The tests are in `Curl.Conformance.Extended.UnitTests/Syslog/SyslogReferenceReceiverCaseTests.cs`.

| ID | Level | Requirement | Covered by |
|----|-------|-------------|------------|
| Syslog:case-S1 | MUST | `-d hello` sends one 48-octet message over UDP, TCP and TLS. | SyslogReferenceReceiverCaseTests.SendCase_ReceiverTakesTheSpecificationsBytes |
| Syslog:case-S2 | MUST | Facility, severity, app, procid and msgid from the query make a 59-octet message. | SyslogReferenceReceiverCaseTests.SendCase_ReceiverTakesTheSpecificationsBytes |
| Syslog:case-S3 | MUST | Structured data from the query is sent with its escape, 81 octets. | SyslogReferenceReceiverCaseTests.SendCase_ReceiverTakesTheSpecificationsBytes |
| Syslog:case-S4 | MUST | `-d café` is sent as UTF-8, 48 octets. | SyslogReferenceReceiverCaseTests.SendCase_ReceiverTakesTheSpecificationsBytes |
| Syslog:case-S5 | MUST | `-T` sends one message for each line that is not empty, 46 octets each, over one connection on TCP and TLS. | SyslogReferenceReceiverCaseTests.SendCase_ReceiverTakesTheSpecificationsBytes |
| Syslog:case-S6 | MUST | `-d ""` sends a 42-octet message with no MSG. | SyslogReferenceReceiverCaseTests.SendCase_ReceiverTakesTheSpecificationsBytes |
| Syslog:case-C1 | MUST | `severity=loud` ends with exit 3 and nothing is sent. | SyslogReferenceReceiverCaseTests.RefusedUrl_EndsWithExit3AndSendsNothing |
| Syslog:case-C2 | MUST | `colour=red` ends with exit 3 and nothing is sent. | SyslogReferenceReceiverCaseTests.RefusedUrl_EndsWithExit3AndSendsNothing |
| Syslog:case-C3 | MUST | `--syslog-transport tcp` to a closed port ends with exit 7. | SyslogReferenceReceiverCaseTests.TcpToAClosedPort_EndsWithExit7 |
| Syslog:case-C4 | MUST | An untrusted certificate ends with exit 60 and the receiver decrypts nothing, under TLS 1.2 and 1.3. | SyslogReferenceReceiverCaseTests.UntrustedCertificate_EndsWithExit60AndTheReceiverDecryptsNothing |
