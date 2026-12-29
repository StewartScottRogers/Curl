cd "$(dirname "$0")"; short() { grep "^h1" | cut -d'|' -f1-3 | sed 's/ up=.*//'; }
for m in "E e.txt" "T c7.txt" "E c7.txt" "T t.txt" "D t.txt" "S t.txt"; do set -- $m; t="$1-$2-lin"
 bash m.sh ref $1 $2 > r.$t; bash m.sh lx1/curl $1 $2 > c.$t; short < r.$t > r.o; short < c.$t > c.o; echo "== linux $m: $(wc -l < r.o) and $(wc -l < c.o) rows"; diff r.o c.o && echo same; done
echo "== truncated file"; bash mt.sh lx1/curl T tr.txt; echo LIN DONE
