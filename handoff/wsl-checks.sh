#!/bin/sh
# Acceptance checks of BL-7187 and BL-7185 with the linux-x64 build against loopback mocks.
# Usage: sh wsl-checks.sh <directory holding the published curl>
build=$1
work=$(mktemp -d)
cp -r "$build" "$work/bin"
chmod +x "$work/bin/curl"
curl="$work/bin/curl"
cd "$work" || exit 1

# A mock that records every request it is sent and answers 200.
cat > mock.sh <<'EOF'
#!/bin/sh
line=$(head -n 1)
printf '%s\n' "$line" >> "$MOCKLOG"
printf 'HTTP/1.1 200 OK\r\nContent-Length: 2\r\nConnection: close\r\n\r\nok'
EOF
chmod +x mock.sh
export MOCKLOG="$work/requests.log"
: > requests.log
socat TCP-LISTEN:18187,bind=127.0.0.1,fork,reuseaddr EXEC:"$work/mock.sh" &
mock=$!
sleep 1

cat > s.json <<'EOF'
{"openapi":"3.0.0","info":{"title":"t","version":"1"},"servers":[{"url":"http://127.0.0.1:18187/echo/v1"}],
"paths":{"/pets/{id}":{"delete":{"operationId":"deletePet","parameters":[{"name":"id","in":"path","required":true,"schema":{"type":"string"}}],"responses":{"200":{"description":"ok"}}}},
"get":{"operationId":"getPet","parameters":[{"name":"id","in":"path","required":true,"schema":{"type":"string"}}],"responses":{"200":{"description":"ok"}}}}}}
EOF

echo "== BL-7187"
for operation in deletePet getPet; do
    for value in 'id=..' 'id=.' 'id=' 'id=7'; do
        : > requests.log
        "$curl" -sS --openapi s.json --operation "$operation" "$value" > out.txt 2> err.txt
        echo "$operation $value exit=$? sent=[$(tr -d '\r' < requests.log)] err=[$(cat err.txt)]"
    done
done

echo "== BL-7185 plugin"
mkdir helpers
cat > helpers/curl-proto-demo <<'EOF'
#!/bin/sh
echo ran >> "$HELPERLOG"
read -r line
echo get
echo
read -r line
echo ok
printf BODY
EOF
chmod +x helpers/curl-proto-demo
export HELPERLOG="$work/helper.log"
PATH="$work/helpers:$PATH"
export PATH
for arguments in '-C -' '-C 2' '-r 0-1' '-C 0' ''; do
    : > helper.log
    printf BO > part
    "$curl" -sS $arguments -o part demo://h/p 2> err.txt
    echo "demo [$arguments] exit=$? part=[$(cat part)] helperRuns=$(wc -l < helper.log) err=[$(cat err.txt)]"
done

echo "== BL-7185 mcp"
for arguments in '-C -' '-C 2' '-r 0-1' ''; do
    : > requests.log
    printf BO > part
    "$curl" -sS -m 10 $arguments -o part mcp://127.0.0.1:18187/mcp 2> err.txt
    echo "mcp [$arguments] exit=$? part=[$(cat part)] requests=$(wc -l < requests.log) err=[$(cat err.txt)]"
done

kill "$mock"
cd / && rm -rf "$work"
