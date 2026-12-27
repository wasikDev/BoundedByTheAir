# Napinanie km wieżyczki i wyjmowanie łuski z ElevenLabs (2026-12-27). Użycie w katalogu mariner/game: bash ../tools/audio/tnij_napinanie.sh <katalog z surowymi mp3>
# Cięcia dobrane do ruchu zamka w Gra/KokpitWieze.cs: FIRE trzaska po ok. 0,5 s, SAFE po 0,4 s, łuska spada po ok. 1,5 s.
set -e
S=${1:?katalog z plikami n1.mp3, t1.mp3, l1.mp3}
E=assets/audio/biblioteka
tnij() { ffmpeg -v error -y -ss $2 -i $S/$1.mp3 -af "aformat=channel_layouts=mono,afade=t=in:d=0.02,loudnorm=I=-18:TP=-2,alimiter=limit=0.89:level=0,afade=t=out:st=$3:d=0.15" -t $4 -ar 44100 -c:a libvorbis -q:a 5 $E/$5.ogg; }
tnij n1 0 1.4 1.55 wieza_napnij
tnij t1 0.45 0.85 1.0 wieza_zamek_tyl
tnij l1 0.75 2.05 2.2 wieza_luska
