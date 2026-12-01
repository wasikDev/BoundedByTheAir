# Źródła dźwięków

- `assets/audio/<grupa>/*.ogg`: synteza w projekcie (`tools/gen_audio.py`),
  własny utwór projektu, CC0.
- `assets/audio/gpt_b17f/`: paczka syntetycznych efektów wnętrza B-17F
  wygenerowana przez użytkownika w ChatGPT i przekazana do projektu
  (2026-11-26). Bez nagrań osób trzecich. Opis: `gpt_b17f/README.md`.
- `assets/audio/gpt_b17f_02/`: druga paczka (flak, wiatr, uszkodzenia,
  silnik), tak samo od użytkownika z ChatGPT, syntetyczna (2026-11-26).
  Opis: `gpt_b17f_02/README.md`.
- `assets/audio/gpt_r83/`: strzały .50, MG 131, MG 151/20, łuski i przeloty
  z części audio paczki `B17F_R83_Zaloga_Audio_Fw190.zip` (od użytkownika
  z ChatGPT, syntetyczne, 2026-11-27), serie pocięte na pojedyncze strzały
  przez `tools/slice_bursts.py`.
- `assets/audio/m2/`: strzały .50 AN/M2 (2026-12-01, `tools/slice_m2_pack.py`).
  - `m2_*` (wszystkie perspektywy, ogony serii): nagranie
    „50 Caliber MG” autorstwa qubodup, https://freesound.org/s/183656/,
    licencja CC0 (wycięte z filmu agencji rządu USA, domena publiczna).
    Użyta tylko część 0–24 s (serie M2HB); perspektywy „przez kadłub”
    i „z daleka” to filtry w projekcie.
  - `brass_m2_*`, `m2_charge_*`: łuski i przeładowanie z paczki
    `B17F_ANM2_sound_effects.zip` (od użytkownika z ChatGPT, synteza).
- Strzały `m2_*` z `gpt_r83` zastąpione przez `assets/audio/m2/` (2026-12-01).
