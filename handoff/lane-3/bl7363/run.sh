#!/bin/sh
# run.sh <curl> <cases> <port> <mode> [host] : one upload per case, all at once. mode T | D | S(tdin) | F
C="$1"; M=$4; H=${5:-127.0.0.1}; D=$(mktemp -d); cd "$D"; dd if=/dev/zero of=big bs=1M count=64 2>/dev/null; n=0
while IFS= read -r line; do case "$line" in h2*) V="--http2-prior-knowledge";; *) V="--http1.1";; esac
X="-HExpect:"; [ $M = E ] && X="-HX:"; case $M in E) U="-T big -HX:y";; T) U="-T big";; D) U="--data-binary @big";; S) U="-T -";; F) U="-F f=@big";; L) U="-L -T big";; esac
( s=$(date +%s); "$C" -q -sSv -m 25 $V $X -w '[%{http_code} up=%{size_upload} down=%{size_download} conns=%{num_connects}]' $U http://$H:$(($3+n))/ >$n.o 2>$n.e <big; r=$?
i=$(grep -v '^[<>{}]\|Trying\|Established\|Connected\|using HTTP\|\[HTTP/2\] \[[0-9]*\] \[\|HTTP/2 with prior\|bytes data\]' $n.e | tr '\r\n' '  ' | cut -c1-420)
echo "$line | $r | $(tr '\n' ' ' <$n.o) | $i | $(($(date +%s)-s))s" >$n.r ) & n=$((n+1)); done < "$2"
wait; i=0; while [ $i -lt $n ]; do cat $i.r; i=$((i+1)); done
