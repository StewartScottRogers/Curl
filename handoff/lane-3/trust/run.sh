C=$1; cd /w; mkdir -p /tmp/capath /tmp/empty; cp rootC.pem /tmp/capath/$(cat rootC.hash).0
D=/etc/ssl/certs; echo "bundle candidates:"; ls -l /etc/ssl/certs/ca-certificates.crt /cacert.pem /etc/ssl/cert.pem 2>/dev/null
$C -q -v -m 5 https://srv:5101/ 2>&1 | grep -aE 'CAfile|CApath|Trust|rust anchors|OpenSSL Trust'
cp rootA.pem $D/$(cat rootA.hash).0
B=$($C -q -v -m 5 https://srv:5101/ 2>&1 | grep -a CAfile | sed 's/.*CAfile: //'); B=${B:-none}; echo "bundle=$B"; [ -f "$B" ] && { echo; cat rootB.pem; } >> "$B"
t() { n="$1"; shift; r=""; for p in 5101:dirA 5102:fileB 5103:givenC; do "$@" -q 2>/dev/null; o=$(eval "$ENVV" "$C -q -sS -o /dev/null -m 5 $n https://srv:${p%%:*}/" 2>&1); r="$r ${p#*:}=$?"; done; echo "[$ENVV] $n =>$r"; }
ENVV=""
for a in "" "--cacert rootC.pem" "--capath /tmp/capath" "--cacert rootC.pem --capath /tmp/empty" "--cacert rootC.pem --capath /tmp/capath" "--cacert rootC.pem --capath $D" "--capath /tmp/empty" "--ca-native" "--cacert rootC.pem --ca-native" "--capath /tmp/capath --ca-native" "--cacert rootC.pem --crlfile /dev/null"; do t "$a" true; done
ENVV="SSL_CERT_DIR=/tmp/capath"; t "" true; t "--cacert rootC.pem" true
ENVV="SSL_CERT_DIR=/tmp/empty"; t "" true; t "--cacert rootC.pem" true
ENVV="SSL_CERT_FILE=/w/rootC.pem"; t "" true; 
ENVV="CURL_CA_BUNDLE=/w/rootC.pem"; t "" true
$C -q -v -m 5 --cacert rootC.pem https://srv:5101/ 2>&1 | grep -aE 'CAfile|CApath|Trust|rust anchors|nable|SSL cert'