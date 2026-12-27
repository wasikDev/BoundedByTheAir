# Biblioteka dźwięków (2026-12-19)

Źródło: nagrania wygenerowane przez użytkownika w ElevenLabs Sound Effects (paczki z 16–18.12.2026), oryginały w plikach projektu
`pbm3d/audio_biblioteka/`. Przygotowanie (mono, 44,1 kHz, .ogg, poziomy, wycięcia, pętle): `mariner/tools/audio/przygotuj_biblioteke.py`.
Przydział do gry: `pbm3d/audio_biblioteka/PRZYDZIAL_DZWIEKOW.md`.

Licencja: ElevenLabs pozwala na użycie komercyjne nagrań z płatnego planu; przed wydaniem trzeba potwierdzić plan, na którym powstały.

## Etap 3 (2026-12-20, ElevenLabs eleven_text_to_sound_v3, płatny plan użytkownika)
Przygotowanie: `tools/audio/przygotuj_efekty.py`, surowe pliki w plikach projektu `pbm3d/efekty_elevenlabs/`.
- `ogien_silnik.ogg`, `ogien_kadlub.ogg` — pętle ognia (zastępują syntezę w Gra/EfektyWyciekow.cs)
- `gasnica.ogg` — pętla gaśnicy CO2 (gra, gdy ubywa gazu)
- `woda_przeciek.ogg` — pętla wody wlewającej się przez przeciek
- `pompa_zezowa.ogg` — pętla ręcznej pompy zęzowej (dźwignia ZEZA_POMPA)
- `torpeda_wybuch.ogg` — wybuch torpedy/bomby w wodzie (Gra/EfektyWalki.cs)
- 2026-12-21 (ElevenLabs sound effects v3, plan płatny): `kotwica_lancuch`, `lina_napieta` (pętla naciągu co 7 s), `ponton_pompowanie`, `wiosla` (załoga w pontonie), `tonienie_kadluba`, `woda_uderzenie_mocne` (przyziemienie ≥2,7 m/s), `oddech_przeciazenie` (>2,5 g), `upadek_stek` (upadek załogi); cięcie: tools/audio/tnij_efekty_v4.sh
- 2026-12-24 (ElevenLabs sound effects v3, plan płatny): `woda_huk_dna` (mocne uderzenie fali o dno, słyszane w kadłubie), `woda_chlust_szyba` (woda na szybach kabiny); cięcie: tools/audio/tnij_woda_ruch.sh
- 2026-12-24 (ElevenLabs sound effects v3, plan płatny): `grzmot_blisko_0/1`, `grzmot_srednio_0/1`, `grzmot_daleko_0/1` (zastąpiły `grzmot`), `burza_wichura` (pętla wiatru od 16 kt); `deszcz_kadlub` podgłośniony; cięcie: tools/audio/tnij_burza.sh, surowe pliki w plikach projektu `pbm3d/burza_dzwieki/surowe/`
- 2026-12-24 (ElevenLabs sound effects v3, plan płatny): `spadochron_otwarcie` (słyszane przez skoczka); cięcie: tools/audio/tnij_spadochron.sh, surowy plik w plikach projektu `pbm3d/spadochron/`
- 2026-12-26 (ElevenLabs sound effects v3, plan płatny): `apteczka_zamek` (otwarcie torby), `apteczka_bandaz` (zakładanie opatrunku); tylko mono i wyrównana głośność, surowe pliki w plikach projektu `pbm3d/apteczka/surowe/`
- 2026-12-26 (ElevenLabs sound effects v3, plan płatny): `kuchnia_nalewanie` (woda i kawa do kubka), `kuchnia_gotowanie` (pętla przy wrzeniu, 7 s, koniec przeniknięty z początkiem); mono, surowe pliki w plikach projektu `pbm3d/kuchnia/surowe/`
- 2026-12-26 (ElevenLabs sound effects v3, plan płatny): `lodz_silnik` (silnik motorówki, pętla 8 s, koniec przeniknięty z początkiem); mono, surowy plik w plikach projektu `pbm3d/baza/rejs/`
- 2026-12-26 (ElevenLabs eleven_v4, plan płatny): głos oficera odpraw `glosy/oficer/*` (głos „Philip - The Voice of Quiet Authority”); cięcie: tools/audio/tnij_glosy.py, surowy plik w plikach projektu `pbm3d/baza/oficer/`
- 2026-12-27 (ElevenLabs sound effects v3, plan płatny): `wieza_pompa` (pompa hydrauliczna wieżyczki), `wieza_obrot` (obrót, dwa nagrania razem), pętle; cięcie: tools/audio/tnij_wieza.sh, surowe pliki w plikach projektu `pbm3d/strzelcy/wiezyczki/surowe/`
- 2026-12-27 (ElevenLabs sound effects v3, plan płatny): kroki `krok_koral_0–4`, `krok_deski_0–4`, `krok_beton_0–4`, `krok_trawa_0–3`, `krok_woda_0–2` i `siada_lawka` (siadanie na drewnianej ławce); cięcie: tools/audio/tnij_kroki.py, surowe pliki w plikach projektu `pbm3d/baza/kroki/`
