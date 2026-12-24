# Grzmoty i wichura z ElevenLabs (2026-12-24). Użycie w katalogu mariner/game: bash ../tools/audio/tnij_burza.sh <katalog z surowymi mp3>
# Cisza z przodu wycięta (opóźnienie dźwięku liczy gra), ogon podciągnięty kompresją, żeby dudnienie było słychać przy silnikach.
set -e
S=${1:?katalog z plikami blisko_*.mp3, srednio_*.mp3, daleko_0.mp3, wichura.mp3}
E=assets/audio/biblioteka
K="-ac 1 -ar 44100 -c:a libvorbis -q:a 5"
KOMP="acompressor=threshold=0.05:ratio=3:attack=15:release=350:makeup=2.5"
grzmot() {  # nazwa, plik, początek [s], długość [s], dodatkowe filtry
  ffmpeg -v error -y -ss $3 -t $4 -i $S/$2.mp3 -af "aformat=channel_layouts=mono,volume=-4dB,highpass=f=28,equalizer=f=90:t=q:w=0.9:g=4,$5,afade=t=in:d=0.004,afade=t=out:st=$(echo "$4-2" | bc):d=2,volume=7dB,alimiter=limit=0.89:level=0:attack=2:release=80" $K $E/$1.ogg
}
# blisko: trzask, a pod ogonem toczący się grzmot ze średniej odległości
for i in 0 1; do
  OD=$([ $i = 0 ] && echo 0.18 || echo 0.10)
  ffmpeg -v error -y -ss $OD -i $S/blisko_$i.mp3 -ss 0.7 -i $S/srednio_1.mp3 -filter_complex \
   "[0]aformat=channel_layouts=mono,volume=-2dB,apad=whole_dur=10[a];[1]aformat=channel_layouts=mono,adelay=450,volume=-5dB[b];[a][b]amix=inputs=2:normalize=0:duration=first,highpass=f=28,equalizer=f=90:t=q:w=0.9:g=4,$KOMP,afade=t=in:d=0.003,afade=t=out:st=8:d=2,volume=7dB,alimiter=limit=0.89:level=0:attack=2:release=80" $K $E/grzmot_blisko_$i.ogg
done
grzmot grzmot_srednio_0 srednio_0 0.95 10 "$KOMP"
grzmot grzmot_srednio_1 srednio_1 0.45 10 "$KOMP"
grzmot grzmot_daleko_0 daleko_0 0.75 10.5 "volume=11dB,$KOMP"
# drugi daleki: średni bez góry (powietrze ją pochłania), wolniejszy
grzmot grzmot_daleko_1 srednio_1 0.2 10.5 "asetrate=44100*0.82,aresample=44100,lowpass=f=260,volume=4dB,$KOMP"
# wichura: pętla, koniec przenika w początek
ffmpeg -v error -y -ss 2 -i $S/wichura.mp3 -t 2 -i $S/wichura.mp3 -filter_complex "[0]aformat=channel_layouts=mono[a];[1]aformat=channel_layouts=mono[b];[a][b]acrossfade=d=1.9:c1=qsin:c2=qsin,volume=1dB,atrim=0:17.98,alimiter=limit=0.89:level=0" $K $E/burza_wichura.ogg
# deszcz o kadłub: nagranie z 19.12 miało RMS −26 dB przy szczytach −1 (pojedyncze stuki) i ginęło pod silnikami; ściśnięte do ok. −16.
# Pierwotny plik jest w historii repozytorium i powstaje z przygotuj_biblioteke.py; $2 = ten plik
[ -z "$2" ] || ffmpeg -v error -y -i "$2" -af "volume=9dB,alimiter=limit=0.89:level=0:attack=1:release=30" $K $E/deszcz_kadlub.ogg
