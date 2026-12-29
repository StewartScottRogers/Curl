# $1 = curl to run, $2 = extra option for every run
cd /w
t() { n="$1"; shift; o=$("$C" -q -sS -m 8 $X --cacert root.pem "$@" 2>&1); c=$?; echo "$n => $c $(echo "$o" | grep -aE '^curl:|signature type|Signature Algorithm:|ublic key type|SSL connection using' | sort -u | tr '\n' '|')"; }
C=$1; X=$2
for p in 5001:srv12 5002:srv13 5005:srv12-rsakx 5006:srv11 5007:srv12-dhe; do t "${p#*:}" https://srv:${p%%:*}/; done
for v in 5003 5004; do
 for k in cli cli256 cli512 cli1 climgf clisalt rsa; do t "$v cert $k" --cert $k.pem --key $k.key https://srv:$v/; done
 t "$v enc" --cert cli.pem --key cli.enc.key --pass pw https://srv:$v/
 t "$v encbad" --cert cli.pem --key cli.enc.key --pass no https://srv:$v/
 t "$v der" --cert cli.der --cert-type DER --key cli.der.key --key-type DER https://srv:$v/
 t "$v p12" --cert cli.p12:pw --cert-type P12 https://srv:$v/
 t "$v trad" --cert cli.pem --key cli.trad.key https://srv:$v/
 t "$v psskey-rsacert" --cert rsa.pem --key cli.key https://srv:$v/
 t "$v otherpss" --cert cli.pem --key cli256.key https://srv:$v/
done