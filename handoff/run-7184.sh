#!/bin/bash
# usage: run-7184.sh <path-to-linux-curl>
curl=$1
d=$(mktemp -d); cd "$d"
head='\x00\x00\x06\x04\x00\x00\x00\x00\x00\x00\x08\x00\x00\x00\x01\x00\x00\x00\x04\x01\x00\x00\x00\x00\x00\x00\x01\x01\x04\x00\x00\x00\x01\x88'
printf "$head"'\x00\x00\x03\x00\x01\x00\x00\x00\x01\x82\x32\x41' > cut.bin
printf "$head"'\x00\x00\x03\x00\x01\x00\x00\x00\x01\x82\x01\x41' > whole.bin
port=18600
for f in cut whole; do
  port=$((port+1))
  socat TCP-LISTEN:$port,bind=127.0.0.1,reuseaddr SYSTEM:"cat $d/$f.bin; timeout 3 cat >/dev/null" & s=$!
  sleep 0.5
  timeout 20 "$curl" -sS --ws-extended-connect h2 -d hello ws://127.0.0.1:$port/$f > out 2> err
  echo "$f: exit $? stdout=[$(cat out)] stderr=[$(cat err)]"
  kill $s 2>/dev/null; wait $s 2>/dev/null
done
rm -rf "$d"