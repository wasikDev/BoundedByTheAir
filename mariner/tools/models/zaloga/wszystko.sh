#!/bin/sh
# Całość: symulacje, części, GLB. sh wszystko.sh <katalog roboczy> [bez_sym]
cd "$(dirname "$0")"; R=$1; mkdir -p "$R/cz"
[ "$2" = bez_sym ] || { for i in kombinezon koszula spodnie; do OMP_NUM_THREADS=2 python3 -B sym.py $i "$R" > "$R/$i.log" 2>&1 & done; wait; }
for i in ${CZ:-kombinezon cialo_A cialo_B cialo_C cialo_D koszula spodnie kamizelka helm buty czapka wlosy sluchawki pas kolnierze}; do echo $i; done | xargs -P4 -I{} sh -c "python3 -B czesci.py {} '$R' '$R/cz' > '$R/cz_{}.log' 2>&1 || echo BLAD {}"
python3 -B zloz.py "$R/cz" "$R/ZALOGA.glb" 2>&1 | tail -1
