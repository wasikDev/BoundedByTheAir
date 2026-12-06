# Dziennik decyzji użytkownika

Każdy wpis: data, decyzja, powód. Nikt (Codex, Claude) nie cofa wpisu bez nowej decyzji użytkownika zapisanej poniżej.
Najnowsze na górze.

| Data | Decyzja | Powód / uwagi |
| --- | --- | --- |
| 2026-12-06 | **Start kodu gry: przygotować pierwszy lot testowy** — mapa Pacyfiku (na razie sam ocean), warunki fizyczne tak realne, jak się da, przy bardzo dobrej optymalizacji. Użytkownik na razie sam modeluje; gra używa tymczasowej bryły (M05.03), łatwej do podmiany | prośba użytkownika w wątku „Przygotować pierwszy testowy lot” |
| 2026-12-05 | **Model lotu i uszkodzeń** (odpowiedzi na sekcję 9 [dokumentu fizyki](https://claude.ai/artifact/6HVUATMWRfwZgdbt3k67HQ)): pilot może urwać skrzydło sterowaniem (>1,5× limitu obciążeń); oderwane części jako fizyczne bryły, limit 20 naraz; uszkodzenia zostają między misjami; woda w kadłubie na razie uproszczona (jeden zbiornik, `CMP_` zostają w modelu na później); kolizja z myśliwcem na razie uproszczona; uginanie skrzydła przez obrót w złączach — tak; 12 pasów na skrzydło; predykcja lotu u pilota-klienta dopiero, gdy opóźnienie zacznie przeszkadzać | decyzje użytkownika z wątku o modelu lotu |
| 2026-12-05 | **Segmenty płatowca mają być niewidoczne** (bez sztucznych, sztywnych podziałów) — osobne siatki `SEG_` odpadają; sposób (ciągła siatka na szkielecie `RIG_`) czeka na akceptację dokumentu fizyki | wymaganie użytkownika |
| 2026-12-05 | **Bez ChatGPT.** Claude: research, plany 2D, wymiary, zadania i ocena modeli, gra; Codex: modelowanie w Blenderze użytkownika według zadań Claude; użytkownik zatwierdza i scala | mniej przekazywania paczek i rozjazdów; Claude ma te same źródła i dostęp do Blendera użytkownika |
| 2026-12-05 | ChatGPT i Codex **czytają** publiczne repo z linków, ale **nie zapisują**; do repo zapisuje tylko Claude (przyjmuje paczki, waliduje, otwiera PR), pliki przenosi użytkownik; Codex opcjonalnie lokalnie | wspólne konto OpenAI ze znajomymi |
| 2026-12-05 | Współpraca: repo jako jedyne źródło prawdy; ChatGPT = research i projekt modelu, Codex = budowa i walidacja modeli w repo, Claude = gra i ocena modeli, użytkownik scala PR-y | spójna praca trzech narzędzi |
| 2026-12-05 | Samolot **PBM-3D**, teatr **Pacyfik 1944**, kampania **VP-202** | PBM-1 nigdy nie walczył z Japonią; pierwszy bojowy dywizjon Marinera na Pacyfiku to VP-202 (PBM-3D, I 1944) |
| 2026-12-05 | Front japoński | wybór użytkownika |
| 2026-12-05 | Gra pisana **od nowa**; kod B-17 tylko jako źródło lekcji | uniknąć przenoszenia długu |
| 2026-12-05 | **Najpierw tylko teoria i rozpisanie** — zero kodu gry przed zatwierdzeniem koncepcji | falstart B-17 |
| 2026-12-05 | Zmiana z B-17 na łódź latającą Mariner; jedyna grywalna maszyna v1.0, inne jako ewentualne DLC | gra The Brave Few (prezentacja 1.12.2026) zajęła niszę B-17 |
| 2026-12-04 | Usterzenie na końcu kadłuba (położenie z M03.x), nie cofać bez nowego dowodu | ustalenie z rekonstrukcji ChatGPT |
| 2026-11-26 | Interakcja: brak „wejścia na stanowisko”; przełączniki działają na stojąco; jedyna akcja stanowiska to siadanie | przeniesione z B-17 jako zasada |
| 2026-11-30 | Nowe/generowane modele pokazywać użytkownikowi (zrzuty z bliska) przed wstawieniem do gry | jakość |

## Otwarte (czekają na decyzję)
- Maksymalna liczba graczy (9?).
- Konkretny egzemplarz (BuNo, oznaczenia) PBM-3D z VP-202.
- Kod B-17: zostaje w tym repo jako archiwum czy Mariner w nowym repo.
