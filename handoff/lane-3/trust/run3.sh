C=/tmp/c; cp /w/curl411 $C; chmod +x $C; cd /w; D=/etc/ssl/certs; cp rootA.pem $D/$(cat rootA.hash).0; { echo; cat rootB.pem; } >> $D/ca-certificates.crt
q() { r=""; for p in 5201:dirA 5202:fileB 5203:givenC; do $C -q -sS -o /dev/null -m 5 --http3-only "$@" https://srv:${p%%:*}/ >/dev/null 2>&1; r="$r ${p#*:}=$?"; done; echo "QUIC $* =>$r"; }
q; q --cacert rootC.pem; q --capath capathC; q --cacert rootC.pem --capath emptydir; q --cacert rootC.pem --capath $D; q --cacert rootC.pem --ca-native; q --cacert bad.pem
CURL_CA_BUNDLE=/w/rootC.pem q; SSL_CERT_FILE=/w/rootC.pem q; SSL_CERT_DIR=/w/emptydir q --cacert rootC.pem
