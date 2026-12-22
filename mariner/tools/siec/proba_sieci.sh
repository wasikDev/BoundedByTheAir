#!/bin/bash
# Próba sieci na jednym komputerze: host + klienci bez okien, potem porównanie śladów stanu.
# GODOT=/ścieżka/godot tools/siec/proba_sieci.sh KATALOG SEKUNDY "flagi hosta" "flagi klientów" [stanowisko…]
# np.: … /tmp/proba 80 "--start=powietrze --wrog=4 --wrog_ciagle" "--celuj --siec-opoznienie=50,10" turret_dorsal turret_tail waist_L waist_P
set -u
D=$(realpath -m "$1"); T=$2; FH=$3; FK=$4; shift 4
GRA=$(cd "$(dirname "$0")/../../game" && pwd)
mkdir -p "$D"; rm -f "$D"/*.jsonl "$D"/*.log
kopia() {   # osobny katalog domowy = osobny znak gracza i ustawienia
    local n=$1; shift
    mkdir -p "$D/dom_$n"
    HOME="$D/dom_$n" timeout $((T + 40)) "${GODOT:-godot}" --headless --max-fps 30 --path "$GRA" -- \
        --nazwa="$n" --slad="$D/$n.jsonl" --zrzut="$D/$n.png" "$@" > "$D/$n.log" 2>&1 &
}
kopia Host --host --stanowisko=pilot --czekaj="$T" $FH
sleep 4
i=0
for st in "${@:-copilot}"; do
    i=$((i + 1)); kopia "G$i" --polacz=127.0.0.1 --stanowisko="$st" --czekaj=$((T - 8)) $FK; sleep 0.5
done
wait
python3 "$(dirname "$0")/porownaj_slady.py" "$D"
