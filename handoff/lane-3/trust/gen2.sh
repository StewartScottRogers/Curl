cd /w
for n in rootA rootB rootC; do openssl req -new -newkey rsa:2048 -nodes -keyout lh$n.key -subj /CN=localhost -out s.csr 2>/dev/null; printf 'subjectAltName=DNS:srv,DNS:localhost,IP:127.0.0.1\nextendedKeyUsage=serverAuth\n' > s.ext
openssl x509 -req -in s.csr -CA $n.pem -CAkey $n.key -days 20 -extfile s.ext -out lh$n.pem 2>/dev/null; done
for n in rootA rootC; do rm -rf d$n; mkdir d$n; : > d$n/index.txt; echo 01 > d$n/crlnumber
printf "[ca]\ndefault_ca=d\n[d]\ndatabase=/w/d$n/index.txt\ncrlnumber=/w/d$n/crlnumber\ndefault_md=sha256\ndefault_crl_days=20\n" > d$n/c.cnf
openssl ca -config d$n/c.cnf -gencrl -cert $n.pem -keyfile $n.key -out $n.crl 2>&1 | tail -1; done
mkdir -p capathC; cp rootC.pem capathC/$(cat rootC.hash).0; mkdir -p emptydir; echo nothing > bad.pem; chmod -R a+rX /w; chmod a+r *.key; ls *.crl