# Cięcie głosów i efektów ElevenLabs z 2026-12-21 (kotwica, ponton, tonienie, załoga, Dumbo, tender, front pogody). Użycie: bash tnij_efekty_v4.sh <katalog> w katalogu mariner/game.
set -e
S=${1:?katalog z plikami ElevenLabs (elevenlabs_v4)}
G=assets/audio/glosy
cut(){ # plik od do wyjscie
 ffmpeg -v error -y -ss $2 -to $3 -i $S/$1 -af "silenceremove=start_periods=1:start_threshold=-45dB:start_silence=0.05,areverse,silenceremove=start_periods=1:start_threshold=-45dB:start_silence=0.05,areverse,afade=t=in:d=0.01" -ac 1 -ar 22050 -c:a libvorbis -q:a 5 $4
}
mkdir -p $G/patrol $G/tender $G/wieza $G/mechanik
cut glos_dumbo.mp3 0.85 8.6 $G/patrol/dumbo_sos.ogg
cut glos_dumbo.mp3 8.95 15.0 $G/patrol/dumbo_namiar.ogg
cut glos_dumbo.mp3 15.4 20 $G/patrol/dumbo_widzimy.ogg
cut glos_tender.mp3 0.2 4.9 $G/tender/kotwica_ok.ogg
cut glos_tender.mp3 5.5 10.0 $G/tender/kotwica_dryfuje.ogg
cut glos_tender.mp3 10.3 15 $G/tender/kotwica_ponton.ogg
cut glos_wieza.mp3 0.07 6.8 $G/wieza/front_nadchodzi.ogg
cut glos_wieza.mp3 7.3 13.0 $G/wieza/front_pulap.ogg
cut glos_wieza.mp3 13.45 18 $G/wieza/front_minal.ogg
cut glos_mechanik.mp3 0.15 3.8 $G/mechanik/woda_kadlub.ogg
cut glos_mechanik.mp3 4.4 7.0 $G/mechanik/paliwo_2.ogg
cut glos_mechanik.mp3 7.7 11.2 $G/mechanik/opuszczac.ogg
cut glos_mechanik.mp3 11.8 16 $G/mechanik/ponton_wsiadac.ogg
E=assets/audio/biblioteka
ef(){ ffmpeg -v error -y -i $S/$1.mp3 -af "silenceremove=start_periods=1:start_threshold=-50dB,areverse,silenceremove=start_periods=1:start_threshold=-50dB,areverse" -ac 1 -ar 44100 -c:a libvorbis -q:a 5 $E/$2.ogg; }
ef kotwica_lancuch kotwica_lancuch; ef lina_napieta lina_napieta; ef ponton_pompowanie ponton_pompowanie; ef wiosla wiosla
ef tonienie_kadluba tonienie_kadluba; ef uderzenie_o_wode woda_uderzenie_mocne; ef oddech_przeciazenie oddech_przeciazenie; ef upadek_stek upadek_stek
