param([string]$Curl,[string]$D)
$n=@{24610='none';24611='good';24612='revoked'}
foreach($t in 'http://foo.test:24620/','https://foo.test:24621/'){ foreach($h in '','--http3','--http3-only'){ foreach($k in '','--doh-insecure'){ foreach($p in 24610..24612){
 $a=@('-q','-sS','-m','8','-k','--ssl-no-revoke','--cacert',"$D\ca.pem",'--doh-cert-status','--doh-url',"https://localhost:$p/dns-query")+@($h,$k|?{$_})+@($t)
 $o=& $Curl @a 2>&1|%{"$_"}; "$t $h $k $($n[$p]) => $LASTEXITCODE $($o -join ' | ')" }}}}
