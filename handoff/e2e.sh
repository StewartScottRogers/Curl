#!/bin/bash
# usage: e2e.sh <path-to-linux-curl> <7200|7186|7181>
curl=$1; here=$(dirname "$(readlink -f "$0")")
d=$(mktemp -d); cp "$here/respond.sh" "$d/respond.sh"; cd "$d"; : > log
serve() { socat "$1" SYSTEM:"bash $d/respond.sh $d $2" & server=$!; sleep 0.5; }
stop() { kill $server 2>/dev/null; wait $server 2>/dev/null; }
case $2 in
  7200) openssl ecparam -name prime256v1 -genkey -noout -out key.pem
        serve TCP-LISTEN:18610,bind=127.0.0.1,reuseaddr,fork dpop
        for u in mcp://127.0.0.1:18610/m signalr://127.0.0.1:18610/hub socketio://127.0.0.1:18610/ ws://127.0.0.1:18610/w http://127.0.0.1:18610/bad http://127.0.0.1:18610/nonce; do
          : > log; case $u in http:*) data="-d order=1";; *) data=;; esac
          timeout 20 "$curl" -sS --max-time 5 --dpop key.pem $data $u >/dev/null 2>err
          echo "$u: exit $? requests=$(grep -c ' HTTP/1.1' log) $(head -1 err)"
          head -1 log
          p=$(grep -m1 -i '^dpop:' log | tr -d '\r' | awk '{print $2}' | cut -d. -f2 | tr '_-' '/+')
          while [ $((${#p} % 4)) -ne 0 ]; do p="$p="; done
          echo "$p" | base64 -d; echo
        done; stop;;
  7186) serve TCP-LISTEN:18611,bind=127.0.0.1,reuseaddr,fork checksum
        sum=$(printf hello | sha1sum | cut -d' ' -f1)
        timeout 30 "$curl" -sS --retry 2 --retry-delay 1 --checksum sha1:$sum http://127.0.0.1:18611/f -o fo -w '%{http_code} r=%{num_retries}\n'
        echo "exit $? file=[$(cat fo)]"; stop;;
  7181) openssl req -x509 -newkey rsa:2048 -nodes -keyout k.pem -out c.pem -days 1 -subj /CN=localhost 2>/dev/null
        serve OPENSSL-LISTEN:18612,bind=127.0.0.1,reuseaddr,fork,cert=c.pem,key=k.pem,verify=0 oci
        printf layer > blob; digest=$(sha256sum blob | cut -d' ' -f1)
        timeout 30 "$curl" -sS -k -T blob oci://127.0.0.1:18612/team/app@sha256:$digest
        echo "exit $?"; cat log; stop;;
esac
cd /; rm -rf "$d"
