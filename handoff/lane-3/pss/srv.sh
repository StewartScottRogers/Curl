cd /w
s() { openssl s_server -accept $1 -www -quiet $2 >/dev/null 2>&1 & }
s 5001 "-tls1_2 -cert srv.pem -key srv.key"
s 5002 "-tls1_3 -cert srv.pem -key srv.key"
s 5003 "-tls1_2 -cert rsasrv.pem -key rsa.key -CAfile root.pem -Verify 3 -verify_return_error"
s 5004 "-tls1_3 -cert rsasrv.pem -key rsa.key -CAfile root.pem -Verify 3 -verify_return_error"
s 5005 "-tls1_2 -cert srv.pem -key srv.key -cipher AES128-GCM-SHA256"
s 5006 "-tls1_1 -cert srv.pem -key srv.key -cipher ALL:@SECLEVEL=0"
s 5007 "-tls1_2 -cert srv.pem -key srv.key -cipher DHE-RSA-AES128-GCM-SHA256"
wait