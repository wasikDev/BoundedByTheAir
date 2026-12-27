# Napęd wieżyczki z ElevenLabs (2026-12-27). Użycie w katalogu mariner/game: bash ../tools/audio/tnij_wieza.sh <katalog z surowymi mp3>
# Pętle: koniec przenika w początek; poziom −20 dBFS RMS (na nim opiera się głośność w Gra/DzwiekWiezy.cs).
set -e
S=${1:?katalog z plikami pompa.mp3, obrot.mp3, wycie.mp3}
E=assets/audio/biblioteka
petla() {  # wejście wav (mono), długość pętli [s], wyjście: ogon za pętlą (1 s) przenika w jej początek
  RMS=$(ffmpeg -hide_banner -i $1 -af volumedetect -f null - 2>&1 | sed -n 's/.*mean_volume: \(.*\) dB/\1/p')
  ffmpeg -v error -y -i $1 -filter_complex "[0]asplit[a][b];[a]atrim=$2:$(echo "$2+1" | bc),asetpts=PTS-STARTPTS[o];[b]atrim=0:$2,asetpts=PTS-STARTPTS,asplit[c][d];[c]atrim=0:1[p];[d]atrim=1:$2,asetpts=PTS-STARTPTS[r];[o][p]acrossfade=d=1:c1=qsin:c2=qsin[x];[x][r]concat=n=2:v=0:a=1,volume=$(echo "-20-($RMS)" | bc)dB,alimiter=limit=0.89:level=0" -ac 1 -ar 44100 -c:a libvorbis -q:a 5 $E/$3.ogg
}
T=$(mktemp -d)
ffmpeg -v error -y -ss 0.3 -t 7.4 -i $S/pompa.mp3 -af "aformat=channel_layouts=mono" -ar 44100 $T/pompa.wav
# obrót: chrobot przekładni i wycie (ton ok. 500 Hz) razem
ffmpeg -v error -y -ss 2.6 -t 4.9 -i $S/obrot.mp3 -ss 2.6 -t 4.9 -i $S/wycie.mp3 -filter_complex "[0]aformat=channel_layouts=mono[a];[1]aformat=channel_layouts=mono,volume=1dB[b];[a][b]amix=inputs=2:normalize=0" -ar 44100 $T/obrot.wav
petla $T/pompa.wav 6.4 wieza_pompa
petla $T/obrot.wav 3.9 wieza_obrot
rm -r $T
