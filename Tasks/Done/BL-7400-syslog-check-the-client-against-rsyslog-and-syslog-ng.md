---
id: BL-7400
title: Syslog: check the client against rsyslog and syslog-ng
priority: High
assignee: Claude
pipeline: feature
depends-on: [BL-7398]
touches: [Extended/Protocols/Syslog/Curl.Extended.Protocol.Syslog.UnitTests/RealCollectors]
requirement: none
created: 2026-12-25
completed: 2026-12-26
---
# BL-7400 — Syslog: check the client against rsyslog and syslog-ng

## Goal

It is measured that rsyslog and syslog-ng accept what Curl sends, over all three carriers.

## Context

Part of the syslog client Surly asked for on 2026-12-25 and Stewart approved for Curl the same day. The spec, version 1, is shared with Surl's collector: https://github.com/StewartScottRogers/Surly/blob/7047e15b3979cc6e2471e53b26c2162e37a7a3f2/Documentation/Planning/Protocols-In-Work/Syslog.md. Version 2 changes nothing Curl does: https://github.com/StewartScottRogers/Surly/blob/d21a8c453/Documentation/Planning/Protocols-In-Work/Syslog.md. The standards win over it: RFC 5424 (message), 5426 (UDP), 6587 (TCP), 5425 (TLS). A fault or gap in the spec goes to Stewart through the coordinating session and is never settled in a task. Expected bytes come from the standards and the spec's tables, never from Surl. This is an extended protocol (ADR-0999, ADR-1177; root CLAUDE.md, "Extensions"); `Curl.Extended.Protocol.DnsQuery.UnitLibrary`, with `--dns-transport`, is the closest model. ADR numbers 1971 to 1973 are set aside for the syslog tasks: check that they are free.

Run both collectors in containers on this computer only, with a throwaway certificate made for the run. A fault this finds is fixed here with a focused unit test, or filed as a task of its own.

## Acceptance criteria

- [x] rsyslog and syslog-ng, with their versions in the Notes, each receive S1 to S6 over UDP, TCP and TLS, and every field they parse matches the spec.
- [x] The commands and collector settings are in the Notes, so the measurement can be repeated.
- [x] Each fault found is fixed with a focused unit test or has a task.
- [x] Changed libraries stay inside the four quality gates by `Measure-CodeQuality.ps1`.
- [x] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

- Quality gates: no library changed, only this file, so they stand as before.
- 2026-12-26, measured on Windows 11 with Curl built from `848e5cc8a4` (work/dark-factory; `dotnet publish Hosts/Curl/Curl.Console -p:PublishAot=false -o <tmp>`), Docker server 29.10.2, Linux containers. **All 36 results (S1 to S6, UDP, TCP, TLS, both collectors) match the spec in every parsed field.** No fault in Curl, no product code changed, no test added.
- Collectors: rsyslog 8.2504.0 (Debian `8.2504.0-1+deb13u2`, `rsyslog` and `rsyslog-gnutls` on `debian:trixie-slim`); syslog-ng 4.13.1 (revision 4.13.1-1, `balabit/syslog-ng:latest`, its `syslog()` source).
- Differences in how a collector writes a value, not in the value: severity `error` is named `err` by both; syslog-ng writes `Z` as `+00:00` and a NIL PROCID, MSGID or STRUCTURED-DATA as empty (rsyslog writes `-`); rsyslog's default writes a line feed in MSG as `#012`.
- S4: the Windows command line `-d café` arrived as UTF-8 `c3 a9` on all carriers.
- One connection: a `-T` file of `alpha`, an empty line, `2 beta` (CRLF), `<13>gamma`, `delta delta`, `epsilon` (no ending) over TCP and over TLS gave five separate messages in each collector inside one logged connection (rsyslog `connection established` / `closed by remote peer`, syslog-ng `connection accepted` / `closed`). `-d` holding a line feed arrived as one message, so the framing is the octet count, not the line feed.
- TLS refusals: with no `--cacert`, exit 60 `SEC_E_UNTRUSTED_ROOT` (also with `--ssl-revoke-best-effort` alone), and no message in either collector's log (each logs only the connection, rsyslog with a GnuTLS "not properly terminated" error).
- **Windows needs more than `--cacert`** for a private CA with no revocation information: `--cacert ca.pem` alone is exit 60 `schannel: the revocation status is unknown`, nothing sent. Windows' own Schannel curl 8.23.0 says the same against the same port, so it is curl's behaviour, not a fault. The TLS results above used `--cacert ca.pem --ssl-revoke-best-effort`. The spec does not say this; reported to the coordinator. The Linux and macOS builds were not measured.

To repeat, in an empty folder holding `rs/`, `ng/`, `conf/`, `certs/`, `out/rsyslog/`, `out/syslog-ng/` (`D` is its absolute path; mount nothing else):

```sh
printf 'FROM debian:trixie-slim\nRUN apt-get update && apt-get install -y --no-install-recommends rsyslog rsyslog-gnutls\n' > rs/Dockerfile
printf 'FROM balabit/syslog-ng:latest\n' > ng/Dockerfile
docker build -t bl7400-rsyslog rs && docker build -t bl7400-syslog-ng ng
# throwaway certificate, in certs/
openssl req -x509 -newkey rsa:2048 -nodes -days 2 -keyout ca.key -out ca.pem -subj "/CN=bl7400 throwaway CA" -addext "basicConstraints=critical,CA:TRUE" -addext "keyUsage=critical,keyCertSign,cRLSign"
openssl req -newkey rsa:2048 -nodes -keyout server.key -out server.csr -subj "/CN=localhost"
printf 'subjectAltName=DNS:localhost,IP:127.0.0.1\nextendedKeyUsage=serverAuth\nbasicConstraints=CA:FALSE\n' > ext.cnf
openssl x509 -req -in server.csr -CA ca.pem -CAkey ca.key -CAcreateserial -days 2 -out server.pem -extfile ext.cnf
docker run -d --name bl7400-rsyslog -p 127.0.0.1:35141:514/udp -p 127.0.0.1:35142:601 -p 127.0.0.1:35143:6514 -v "$D/conf:/conf:ro" -v "$D/certs:/certs:ro" -v "$D/out/rsyslog:/out" bl7400-rsyslog rsyslogd -n -f /conf/rsyslog.conf -i /tmp/rsyslogd.pid
docker run -d --name bl7400-syslog-ng -p 127.0.0.1:35241:514/udp -p 127.0.0.1:35242:601 -p 127.0.0.1:35243:6514 -v "$D/conf:/conf:ro" -v "$D/certs:/certs:ro" -v "$D/out/syslog-ng:/out" --entrypoint syslog-ng bl7400-syslog-ng -F -v --no-caps -f /conf/syslog-ng.conf
# Q='host=web1&time=2026-12-25T10:00:00Z'; rsyslog ports 3514x, syslog-ng 3524x (1 UDP, 2 TCP, 3 TLS)
curl -sS <carrier> -d hello "<url>/?$Q"                                                  # S1
curl -sS <carrier> -d "disk full" "<url>/?$Q&facility=local0&severity=error&app=backup&procid=42&msgid=DISK"   # S2
curl -sS <carrier> -d shipped "<url>/?$Q&sd=%5Border%4032473%20id%3D%227%22%20note%3D%22a%5C%5Db%22%5D"        # S3
curl -sS <carrier> -d café "<url>/?$Q"                                                   # S4
curl -sS <carrier> -T lines.txt "<url>/?$Q"       # S5, lines.txt is "one\n\ntwo\n"
curl -sS <carrier> -d "" "<url>/?$Q"              # S6
# <carrier> <url>: UDP "" syslog://127.0.0.1:35x41; TCP "--syslog-transport tcp" syslog://127.0.0.1:35x42;
# TLS "--cacert certs/ca.pem --ssl-revoke-best-effort" syslogs://127.0.0.1:35x43
docker rm -f bl7400-rsyslog bl7400-syslog-ng && docker rmi bl7400-rsyslog bl7400-syslog-ng
```

`conf/rsyslog.conf`:

```
global(processInternalMessages="on" workDirectory="/tmp" parser.permitSlashInProgramName="on"
       defaultNetstreamDriver="gtls"
       defaultNetstreamDriverCAFile="/certs/ca.pem"
       defaultNetstreamDriverCertFile="/certs/server.pem"
       defaultNetstreamDriverKeyFile="/certs/server.key")
module(load="imudp")
module(load="imtcp" notifyOnConnectionOpen="on" notifyOnConnectionClose="on")

template(name="fields" type="list") {
  constant(value="PRI=[")        property(name="pri")
  constant(value="] FACILITY=[") property(name="syslogfacility-text")
  constant(value="] SEVERITY=[") property(name="syslogseverity-text")
  constant(value="] TIMESTAMP=[") property(name="timereported" dateFormat="rfc3339")
  constant(value="] HOST=[")     property(name="hostname")
  constant(value="] APP=[")      property(name="app-name")
  constant(value="] PROCID=[")   property(name="procid")
  constant(value="] MSGID=[")    property(name="msgid")
  constant(value="] SD=[")       property(name="structured-data")
  constant(value="] VERSION=[")  property(name="protocol-version")
  constant(value="] MSG=[")      property(name="msg")
  constant(value="] RAW=[")      property(name="rawmsg")
  constant(value="]\n")
}

ruleset(name="udp") { action(type="omfile" file="/out/udp.log" template="fields") }
ruleset(name="tcp") { action(type="omfile" file="/out/tcp.log" template="fields") }
ruleset(name="tls") { action(type="omfile" file="/out/tls.log" template="fields") }

input(type="imudp" port="514" ruleset="udp")
input(type="imtcp" port="601" ruleset="tcp" supportOctetCountedFraming="on"
      streamDriver.name="ptcp" streamDriver.mode="0")
input(type="imtcp" port="6514" ruleset="tls" supportOctetCountedFraming="on"
      streamDriver.name="gtls" streamDriver.mode="1" streamDriver.authMode="anon")

# rsyslog's own messages, so a refused handshake can be seen.
syslog.* action(type="omfile" file="/out/internal.log")
```

`conf/syslog-ng.conf`:

```
@version: 4.2
options { keep-hostname(yes); ts-format(iso); };

source s_udp { syslog(transport("udp") port(514)); };
source s_tcp { syslog(transport("tcp") port(601)); };
source s_tls { syslog(transport("tls") port(6514)
                      tls(key-file("/certs/server.key") cert-file("/certs/server.pem") peer-verify(no))); };
source s_internal { internal(); };

template t_fields {
  template("PRI=[${PRI}] FACILITY=[${FACILITY}] SEVERITY=[${LEVEL}] TIMESTAMP=[${S_ISODATE}] HOST=[${HOST}] APP=[${PROGRAM}] PROCID=[${PID}] MSGID=[${MSGID}] SD=[${SDATA}] MSG=[${MESSAGE}]\n");
};

destination d_udp { file("/out/udp.log" template(t_fields)); };
destination d_tcp { file("/out/tcp.log" template(t_fields)); };
destination d_tls { file("/out/tls.log" template(t_fields)); };
destination d_internal { file("/out/internal.log"); };

log { source(s_udp); destination(d_udp); };
log { source(s_tcp); destination(d_tcp); };
log { source(s_tls); destination(d_tls); };
log { source(s_internal); destination(d_internal); };
```

## Log

- 2026-12-25: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: 62915e67 7b3baef2 13854145 162f8b9f 5b435bc9.
- 2026-12-26: Doing -> Done. CI run 52037803900 passed on the same code
