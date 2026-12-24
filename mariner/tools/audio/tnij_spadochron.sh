# Otwarcie spadochronu z ElevenLabs (2026-12-24). Użycie: bash tnij_spadochron.sh <surowy mp3> w katalogu mariner/game.
# Trzask napełnionej czaszy (3,0 s nagrania) wypada 1,9 s po wyjściu czaszy z pokrowca, jak w Sim/PozaSamolotem.cs.
set -e
ffmpeg -v error -y -ss 1.1 -i "${1:?surowy mp3}" -af "aformat=channel_layouts=mono,afade=t=in:d=0.1,volume=8dB,alimiter=limit=0.9:level=0,afade=t=out:st=3.2:d=0.6" -ac 1 -ar 44100 -c:a libvorbis -q:a 5 assets/audio/biblioteka/spadochron_otwarcie.ogg
