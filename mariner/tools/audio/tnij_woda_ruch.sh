# Huk dna i chlust na szyby z ElevenLabs (2026-12-24). Użycie: bash tnij_woda_ruch.sh <katalog z surowymi mp3> w katalogu mariner/game.
set -e
S=${1:?katalog z plikami huk_surowy.mp3, huk2_surowy.mp3, chlust_surowy.mp3}
E=assets/audio/biblioteka
K="-ac 1 -ar 44100 -c:a libvorbis -q:a 5"
# huk: czyste uderzenie (huk2) z podbitym 120 Hz, żeby było je słychać na małych głośnikach, plus dudnienie blach (huk)
ffmpeg -v error -y -ss 0 -t 1.6 -i $S/huk2_surowy.mp3 -ss 6.42 -t 1.5 -i $S/huk_surowy.mp3 -filter_complex \
 "[0]aformat=channel_layouts=mono,highpass=f=38,equalizer=f=120:t=q:w=0.8:g=7[a];[1]aformat=channel_layouts=mono,highpass=f=60,afade=t=in:d=0.03,volume=1.6[b];[a][b]amix=inputs=2:normalize=0:duration=first,afade=t=out:st=0.9:d=0.7,volume=0.85,alimiter=limit=0.9:level=0" $K $E/woda_huk_dna.ogg
ffmpeg -v error -y -ss ${CHLUST_OD:-0.66} -t 2.0 -i $S/chlust_surowy.mp3 -af "aformat=channel_layouts=mono,afade=t=in:d=0.01,afade=t=out:st=1.2:d=0.8,volume=0.72,alimiter=limit=0.9:level=0" $K $E/woda_chlust_szyba.ogg
