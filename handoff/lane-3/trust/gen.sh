cd /w
for n in rootA rootB rootC; do openssl req -x509 -newkey rsa:2048 -nodes -keyout $n.key -out $n.pem -subj /CN=$n -days 30 -addext basicConstraints=critical,CA:true -addext keyUsage=critical,keyCertSign,cRLSign 2>/dev/null
 openssl req -new -newkey rsa:2048 -nodes -keyout srv$n.key -subj /CN=srv -out s.csr 2>/dev/null; printf 'subjectAltName=DNS:srv\nextendedKeyUsage=serverAuth\n' > s.ext
 openssl x509 -req -in s.csr -CA $n.pem -CAkey $n.key -days 20 -extfile s.ext -out srv$n.pem 2>/dev/null; h=$(openssl x509 -hash -noout -in $n.pem); echo "$n $h"; echo $h > $n.hash; done
chmod a+r *