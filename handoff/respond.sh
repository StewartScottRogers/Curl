#!/bin/bash
# One request per connection: log head to $1/log, answer with the case in $2.
dir=$1; mode=$2
IFS= read -r line; line=${line%$'\r'}; echo "$line" >> "$dir/log"; len=0
while IFS= read -r h; do h=${h%$'\r'}; [ -z "$h" ] && break
  case "${h,,}" in content-length:*) len=${h#*: };; dpop:*) echo "$h" >> "$dir/log";; esac; done
[ "$len" -gt 0 ] && head -c "$len" >/dev/null
reply() { printf 'HTTP/1.1 %s\r\n%bContent-Length: %s\r\nConnection: close\r\n\r\n%s' "$1" "$2" "${#3}" "$3"; }
case $mode in
  dpop) n=$(wc -l < "$dir/log")
        case "$line" in
          *"/bad "*) reply "400 Bad Request" "DPoP-Nonce: n$n\r\n" "bad request";;
          *"/nonce "*) if [ -e "$dir/asked" ]; then reply "200 OK" "" ok; else : > "$dir/asked"; reply "401 Unauthorized" "DPoP-Nonce: n1\r\nWWW-Authenticate: DPoP error=\"use_dpop_nonce\"\r\n" no; fi;;
          *) reply "200 OK" "" ok;;
        esac;;
  checksum) if [ -e "$dir/asked" ]; then reply "200 OK" "" hello; else : > "$dir/asked"; reply "503 Service Unavailable" "" busy; fi;;
  oci) case "$line" in
          "HEAD /v2/"*) reply "307 Temporary Redirect" "Location: /storage/blob\r\n" "";;
          "HEAD /storage/"*) reply "200 OK" "" "";;
          *) reply "500 Unexpected" "" "";;
        esac;;
esac
