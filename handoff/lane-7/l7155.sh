#!/bin/bash
# usage: l7155.sh <dir with lin-curl and lin-mock>
unset http_proxy https_proxy HTTPS_PROXY ALL_PROXY all_proxy
export DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1
W=$(mktemp -d); cp -r "$1/lin-curl" "$1/lin-mock" $W/; chmod +x $W/lin-curl/* $W/lin-mock/*; cd $W; trap 'kill $(jobs -p) 2>/dev/null; rm -rf $W' EXIT
C=$W/lin-curl/curl; [ -x $C ] || C=$W/lin-curl/Curl.Console; $C -V | head -1; head -c 3000000 /dev/zero > f; p=48155
for how in tls plain; do for mode in now data never; do p=$((p+1)); $W/lin-mock/mock $p early $mode $([ $how = plain ] && echo plain) > m.log 2>&1 & sleep 1.5
 if [ $how = tls ]; then a="--http2 https"; else a="--http2-prior-knowledge http"; fi; set -- $a
 good=0; two=0; for i in $(seq 20); do o=$($C -q -sSk -m 20 -Z --no-progress-meter $1 -w "%{http_code}/%{exitcode} " --data-binary @f -o "o#1" "$2://127.0.0.1:$p/s.bin?[1-5]" 2>e); x=$?; n=$(echo $o | wc -w); [ $x = 2 ] && two=$((two+1)); [ $n = 5 ] && good=$((good+1)); echo "$x | $o | $(head -c 100 e)" >> r-$how-$mode; done
 echo "$how $mode: five lines $good/20, exit 2: $two"; sort r-$how-$mode | uniq -c; done; done
