# m.sh <ref|dir> <mode> [cases]
export MSYS_NO_PATHCONV=1; B="C:/Users/Stewart Rogers/AppData/Local/Temp/claude/s/966594786642/scratchpad/b"; N=l3-pl-$(echo $1 | tr / -)-$2; K=${3:-cases.txt}
docker rm -f $N >/dev/null 2>&1
docker run -d --name $N --cpus 4 -e DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1 -v "$B:/w" mcr.microsoft.com/dotnet/sdk:10.0 pwsh -NoProfile -File /w/pl/srv.ps1 5000 /w/pl/$K >/dev/null
for i in $(seq 40); do docker logs $N 2>&1 | grep -q ready && break; sleep 1; done
if [ $1 = ref ]; then docker run --rm --network container:$N -v "$B:/w" --entrypoint sh i81b4u/byo-curl:8.24.0-2026121601 /w/pl/run.sh /opt/byo-curl/bin/curl /w/pl/$K 5000 $2
else docker exec $N sh /w/pl/run.sh /w/$1/curl /w/pl/$K 5000 $2; fi
echo "--- server"; docker logs $N 2>&1 | grep "drained\|#[2-9]\|rror" | sort; docker rm -f $N >/dev/null
