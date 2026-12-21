# Głosy radia (ATA)

Wygenerowane w ElevenLabs (model eleven_v4, płatny plan użytkownika, 2026-12-20), każdy głos jednym ujęciem, pocięte skryptem
`mariner/tools/audio/tnij_glosy.py`. Surowe ujęcia: pliki projektu `pbm3d/glosy_radia/surowe/`.

| Katalog | Rola | Głos ElevenLabs |
|---|---|---|
| wieza/ | wieża bazy (kanał 1) i komunikaty bazy o IFF | Andrew – Fifties Announcer (`p0Gik0TBCfzjohLCb7Mr`) |
| patrol/ | drugi Mariner na kanale patrolu (kanał 2) | Jacob L. – Military & Tactical Commander (`qQ6yw8h6WDUGtFoZPHRq`) |
| tender/ | tender w bazie (kanał 3) | Dale – Deadpan & Southern (`YUV6QMQkHFvJu0y8DX2t`) |
| mechanik/ | interkom: mechanik pokładowy (silniki 1 = lewy, 2 = prawy, bezpieczniki, agregat, kuchnia) | JB – Nothing Normal American (`CCub67R4ok5tmWzzPdWM`) |
| strzelec/ | interkom: strzelec/obserwator (myśliwce „na godzinie”, trafienia, ranni) | Harry – Fierce Warrior (`SOYHLrjzK2X1ezoPC6cr`) |
| bombardier/ | interkom: bombardier (bomby, torpedy, pożary w kadłubie, woda, radar) | John – Brooklyn native (`Bhv3xHWjiDw4Wlipcg1u`) |

Cyfry 0–9 (`9` = „niner”) są w każdym katalogu osobno; `wieza/morze_1..6` = stan morza calm…very rough.

Dodatek 2026-12-21 (ElevenLabs eleven_v4, plan płatny, te same głosy): `patrol/dumbo_sos|dumbo_namiar|dumbo_widzimy` (Dumbo), `tender/kotwica_ok|kotwica_dryfuje|kotwica_ponton`,
`wieza/front_pulap|front_nadchodzi|front_minal` (front pogody), `mechanik/woda_kadlub|paliwo_2|opuszczac|ponton_wsiadac`. Cięcie: tools/audio/tnij_efekty_v4.sh. Nieużywane na razie: `tender/kotwica_dryfuje|kotwica_ponton`, `mechanik/paliwo_2` (brak takich zdarzeń w grze).
