cd /w
q() { openssl "$@" 2>>gen.log || { echo "FAIL $*"; tail -3 gen.log; }; }
q req -x509 -newkey rsa:2048 -nodes -keyout root.key -out root.pem -subj /CN=lane3root -days 30 -addext basicConstraints=critical,CA:true
leaf() { # name keyfile subj ext
 q req -new -key $2 -subj "$3" -out $1.csr; printf "$4" > $1.ext
 q x509 -req -in $1.csr -CA root.pem -CAkey root.key -days 20 -extfile $1.ext -out $1.pem; }
q genpkey -algorithm RSA-PSS -pkeyopt rsa_keygen_bits:2048 -out srv.key
q genpkey -algorithm RSA-PSS -pkeyopt rsa_keygen_bits:2048 -out cli.key
q genpkey -algorithm RSA-PSS -pkeyopt rsa_keygen_bits:2048 -pkeyopt rsa_pss_keygen_md:sha256 -pkeyopt rsa_pss_keygen_mgf1_md:sha256 -pkeyopt rsa_pss_keygen_saltlen:32 -out cli256.key
q genpkey -algorithm RSA-PSS -pkeyopt rsa_keygen_bits:2048 -pkeyopt rsa_pss_keygen_md:sha512 -pkeyopt rsa_pss_keygen_mgf1_md:sha512 -pkeyopt rsa_pss_keygen_saltlen:64 -out cli512.key
q genpkey -algorithm RSA-PSS -pkeyopt rsa_keygen_bits:2048 -pkeyopt rsa_pss_keygen_md:sha1 -pkeyopt rsa_pss_keygen_mgf1_md:sha1 -pkeyopt rsa_pss_keygen_saltlen:20 -out cli1.key
q genpkey -algorithm RSA-PSS -pkeyopt rsa_keygen_bits:2048 -pkeyopt rsa_pss_keygen_md:sha256 -pkeyopt rsa_pss_keygen_mgf1_md:sha1 -pkeyopt rsa_pss_keygen_saltlen:32 -out climgf.key
q genpkey -algorithm RSA-PSS -pkeyopt rsa_keygen_bits:2048 -pkeyopt rsa_pss_keygen_md:sha256 -pkeyopt rsa_pss_keygen_mgf1_md:sha256 -pkeyopt rsa_pss_keygen_saltlen:48 -out clisalt.key
q genpkey -algorithm RSA -pkeyopt rsa_keygen_bits:2048 -out rsa.key
leaf srv srv.key /CN=pss-srv 'subjectAltName=DNS:srv\nextendedKeyUsage=serverAuth\n'
for k in cli cli256 cli512 cli1 climgf clisalt rsa; do leaf $k $k.key /CN=$k 'extendedKeyUsage=clientAuth\n'; done
leaf rsasrv rsa.key /CN=rsasrv 'subjectAltName=DNS:srv\nextendedKeyUsage=serverAuth\n'
q pkcs8 -topk8 -in cli.key -passout pass:pw -out cli.enc.key
q pkey -in cli.key -outform DER -out cli.der.key
q x509 -in cli.pem -outform DER -out cli.der
q pkcs12 -export -inkey cli.key -in cli.pem -passout pass:pw -out cli.p12
# the RSA key of the PSS pair, as rsaEncryption, and a PSS key over the plain RSA certificate's numbers
q rsa -in cli.key -traditional -out cli.trad.key
head -1 cli.trad.key; ls | tr '\n' ' '