#!/bin/sh
# trunc.sh <curl> <port>: the file shrinks while the server holds up its upload, after a 200's head
cd "$(mktemp -d)"; dd if=/dev/zero of=big bs=1M count=64 2>/dev/null
( sleep 2; truncate -s 20M big ) &
s=$(date +%s); "$1" -q -sSv -m 25 --http1.1 -HExpect: -T big http://127.0.0.1:$2/ >o 2>e; echo "exit $? after $(($(date +%s)-s))s; $(grep '^\*\|^curl' e | tail -5 | tr '\n' ' ')"
