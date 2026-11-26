#!/usr/bin/env python3
"""Schematy instalacji B-17F z tych samych danych, z których powstaje
data/aircraft/testbox/systems.tres (tools/gen_systems_data.py).

Zapisuje docs/systems/ELEKTRYKA.md i docs/systems/PALIWO.md (schematy
Mermaid, które GitHub rysuje, i tabele elementów). Schemat zawsze zgadza
się z symulacją, bo czyta tę samą topologię. Uruchom po każdej zmianie
gen_systems_data.py:

    python3 tools/gen_systems_docs.py
"""
import os
import re
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import gen_systems_data as g  # noqa: E402

ROOT = g.ROOT
OUT_DIR = os.path.join(ROOT, "docs/systems")

# --- Nazwy po polsku ---------------------------------------------------------

BUS_NAMES = {
    "main": "Szyna główna<br/>(skrzynka za pilotami)",
    "bat_L": "Szyna akumulatora L", "bat_R": "Szyna akumulatora P",
    "radio": "Szyna radiowa<br/>(przedział radiooperatora)",
    "aft": "Szyna tylna<br/>(kadłub, wieżyczka kulowa)",
}
for _i in range(1, 5):
    BUS_NAMES["nacelle_%d" % _i] = "Gondola %d" % _i

# Odbiorniki powtarzane na każdy silnik łączymy w jeden blok schematu.
LOAD_GROUPS = [
    (r"starter_\d", "Rozruszniki inercyjne 1-4"),
    (r"feather_pump_\d", "Pompy chorągiewkowania 1-4"),
    (r"booster_\d", "Pompy pomocnicze paliwa (booster) 1-4"),
    (r"fuel_shutoff_\d", "Napędy zaworów odcinających paliwo 1-4"),
    (r"suit_.*", "Kombinezony grzewcze"),
]
LOAD_NAMES = {
    "fuel_transfer_pump": "Pompa przelewu paliwa", "gear_motor": "Silnik podwozia",
    "flap_motor": "Silnik klap", "bomb_door_motor": "Silnik drzwi bomb",
    "top_turret": "Wieżyczka górna", "ball_turret": "Wieżyczka kulowa",
    "inverter_main": "Przetwornica główna (AC 400 Hz)", "inverter_spare": "Przetwornica zapasowa",
    "pitot_heat": "Grzanie rurki Pitota", "instrument_lights": "Oświetlenie przyrządów",
    "landing_lights": "Reflektory lądowania", "command_radio": "Radio dowodzenia",
    "radio_compass": "Radiokompas", "interphone": "Interkom",
    "liaison_tx": "Nadajnik łącznikowy", "liaison_rx": "Odbiornik łącznikowy",
}
KIND_DC = {0: "rezystancyjny", 1: "stała moc (odpada przy niskim napięciu)", 2: "silnik"}
SRC_KIND = {0: "prądnica", 1: "akumulator", 2: "zewnętrzne / APU"}
STATION = {"pilot": "pilot", "copilot": "drugi pilot", "bombardier": "bombardier", "navigator": "nawigator",
           "engineer": "mechanik", "radio": "radiooperator", "ball": "strzelec kulowy", "waist_L": "strzelec burtowy L",
           "waist_R": "strzelec burtowy P", "tail": "strzelec ogonowy"}

FL_KIND = {0: "przewód", 1: "zawór", 2: "zawór zwrotny", 3: "zawór nadmiarowy", 4: "pompa", 5: "reduktor"}
NODE_KIND = {0: "zbiornik", 1: "przewód", 2: "akumulator", 3: "gaz"}


def F(o, k, d=None):
    return o.fields.get(k, d)


def fuse_txt(p):
    if p is None:
        return ""
    t = "wyłącznik" if F(p, "resettable") else "bezpiecznik"
    return "%s %d A" % (t, round(F(p, "rating_a")))


def gal(l):
    return l / g.GAL


# --- Elektryka -------------------------------------------------------------

def electrical_md():
    net = g.electrical()
    buses, sources, links, loads = (F(net, k) for k in ("buses", "sources", "links", "loads"))
    m = ["flowchart LR"]
    m.append("  classDef src fill:#fde68a,stroke:#b45309,color:#111")
    m.append("  classDef bus fill:#bfdbfe,stroke:#1d4ed8,color:#111,stroke-width:2px")
    m.append("  classDef load fill:#e5e7eb,stroke:#374151,color:#111")
    for b in buses:
        bid = str(F(b, "id"))
        m.append('  %s[["%s"]]:::bus' % (bid, BUS_NAMES.get(bid, bid)))
    for s in sources:
        sid = str(F(s, "id"))
        k = F(s, "kind")
        if k == 0:
            lab = "Prądnica %s<br/>%d A, %.1f V" % (sid[-1], F(s, "rated_a"), F(s, "nominal_v"))
        elif k == 1:
            lab = "Akumulator %s<br/>24 V, %d Ah" % ("lewy" if sid.endswith("L") else "prawy", F(s, "capacity_ah"))
        else:
            lab = "APU (agregat)<br/>%d A" % F(s, "rated_a")
        m.append('  %s(["%s"]):::src' % (sid, lab))
        relay = "regulator + przekaźnik zwrotny" if k == 0 else "wyłącznik"
        m.append('  %s -- "%s" --> %s' % (sid, relay, F(s, "bus")))
    for k in links:
        lab = "kabel"
        if F(k, "protection") is not None:
            lab = "kabel, " + fuse_txt(F(k, "protection"))
        a, b = F(k, "from"), F(k, "to")
        m.append('  %s == "%s" === %s' % (a, lab, b))
    # Odbiorniki wg szyn, grupowane.
    per_bus = {}
    for l in loads:
        lid = str(F(l, "id"))
        name = None
        for pat, gname in LOAD_GROUPS:
            if re.fullmatch(pat, lid):
                name = gname
                break
        key = (str(F(l, "bus")), name or LOAD_NAMES.get(lid, lid))
        per_bus.setdefault(key, []).append(l)
    for idx, ((bid, name), group) in enumerate(per_bus.items()):
        l0 = group[0]
        detail = fuse_txt(F(l0, "protection"))
        if name == "Kombinezony grzewcze":
            detail = ", ".join(STATION[str(F(x, "id"))[5:]] for x in group)
        elif F(l0, "kind") != 2 and F(l0, "power_w"):
            detail = "%d W, %s" % (F(l0, "power_w"), detail)
        m.append('  L%d["%s<br/><small>%s</small>"]:::load' % (idx, name, detail))
        m.append("  %s --> L%d" % (bid, idx))

    rows = []
    for l in loads:
        lid = str(F(l, "id"))
        k = F(l, "kind")
        if k == 2:
            val = "rozruch %d A, praca %d A, rozpęd %.1f s" % (F(l, "stall_a"), F(l, "run_a"), F(l, "spin_up_s"))
        else:
            val = "%d W" % F(l, "power_w")
        rows.append("| `%s` | %s | %s | %s | %s | `%s` |" % (
            lid, F(l, "bus"), KIND_DC[k], val, fuse_txt(F(l, "protection")) or "-", F(l, "control") or "zawsze"))
    src_rows = []
    for s in sources:
        k = F(s, "kind")
        extra = ("%d A, pełne napięcie od %d obr/min" % (F(s, "rated_a"), F(s, "drive_full"))) if k == 0 else \
                ("%d Ah, %.1f V" % (F(s, "capacity_ah"), F(s, "nominal_v")) if k == 1 else "%d A" % F(s, "rated_a"))
        src_rows.append("| `%s` | %s | %s | %s | `%s` |" % (F(s, "id"), SRC_KIND[k], F(s, "bus"), extra, F(s, "control")))

    return "\n".join([
        "# Instalacja elektryczna 24 V B-17F",
        "",
        "> Plik generowany przez `tools/gen_systems_docs.py` z tych samych danych co symulacja",
        "> (`tools/gen_systems_data.py`). Nie edytuj ręcznie. Liczby to `HIST-TODO` wg AN 01-20EF-1.",
        "",
        "## Schemat",
        "",
        "Żółte: źródła prądu. Niebieskie: szyny (miejsca, gdzie łączą się kable). Szare: odbiorniki.",
        "Podwójna linia to kabel między szynami; kabel ma opór, więc długi przewód do ogona daje",
        "spadek napięcia przy dużym prądzie, a jego przecięcie odcina wszystko za nim.",
        "",
        "```mermaid",
        "\n".join(m),
        "```",
        "",
        "## Jak to działa",
        "",
        "1. **Prądnice** w gondolach dają prąd dopiero od ok. 1400 obr/min silnika. Każda ma regulator",
        "   napięcia (utrzymuje 28,5 V) i przekaźnik zwrotny: łączy prądnicę z szyną, gdy jej napięcie",
        "   jest wyższe niż szyny, i rozłącza, gdy prąd zaczyna płynąć wstecz (stojący silnik).",
        "2. **Akumulatory** trzymają szynę, gdy silniki stoją, i dają prąd do rozruchu. Mają pojemność",
        "   w Ah, na mrozie słabną, a ładowane przyjmują coraz mniej prądu, im są pełniejsze.",
        "3. **Szyna główna** zbiera wszystko. Symulacja co krok liczy napięcia wszystkich szyn naraz",
        "   (prawa Kirchhoffa), więc napięcie spada, gdy włączysz duży odbiornik, a prądnice same",
        "   dzielą się obciążeniem.",
        "4. **Odbiorniki**: silniki (rozruszniki, podwozie, klapy, pompy) pobierają duży prąd przy",
        "   ruszaniu i mniejszy, gdy się rozkręcą; radia i przetwornice pobierają stałą moc i wyłączają",
        "   się, gdy napięcie spadnie poniżej ok. 20 V; grzałki i światła to zwykłe oporniki.",
        "5. **Bezpieczniki i wyłączniki** nagrzewają się od prądu ponad znamionowy (I²t). Bezpiecznik",
        "   się przepala i trzeba go wymienić; wyłącznik można włączyć ponownie.",
        "",
        "## Co się dzieje przy uszkodzeniach",
        "",
        "| Usterka | Skutek w symulacji |",
        "|---|---|",
        "| Przecięty kabel do radia (komora bombowa) | szyna radiowa i tylna bez prądu: interkom, radio, wieżyczka kulowa, kombinezony z tyłu |",
        "| Zwarcie odbiornika | duży prąd, bezpiecznik przepala się po chwili; do tego czasu napięcie szyny spada |",
        "| Zwarcie szyny | prądnice dają prąd maksymalny, napięcie bliskie zera, wszystko na szynie gaśnie |",
        "| Prądnica stoi (silnik zgaszony, chorągiewka) | przekaźnik zwrotny ją odłącza, pozostałe przejmują obciążenie |",
        "| Wszystkie prądnice stoją | akumulatory tracą ok. 7% na minutę przy pełnym obciążeniu, po kilkunastu minutach napięcie < 20 V i radia gasną |",
        "| Zatarty silnik elektryczny (np. podwozia) | stoi, pobiera prąd rozruchowy, aż przepali bezpiecznik |",
        "",
        "## Źródła",
        "",
        "| Element | Rodzaj | Szyna | Dane | Przełącznik |",
        "|---|---|---|---|---|",
    ] + src_rows + [
        "",
        "## Odbiorniki",
        "",
        "| Element | Szyna | Rodzaj | Dane | Zabezpieczenie | Przełącznik |",
        "|---|---|---|---|---|---|",
    ] + rows + [""]), "\n".join(m)


# --- Paliwo ------------------------------------------------------------------

def fuel_md():
    net = g.fuel()
    nodes, links = F(net, "nodes"), F(net, "links")
    m = ["flowchart TB"]
    m.append("  classDef tank fill:#fde68a,stroke:#b45309,color:#111,stroke-width:2px")
    m.append("  classDef line fill:#e5e7eb,stroke:#374151,color:#111")
    m.append("  classDef carb fill:#bbf7d0,stroke:#15803d,color:#111")
    names = {}
    for n in nodes:
        nid = str(F(n, "id"))
        if F(n, "kind") == 0:
            if nid.startswith("tokyo"):
                lab = "Tokyo %s<br/>%d gal, bez wskaźnika" % ("lewy" if nid.endswith("L") else "prawy", round(gal(F(n, "volume_l"))))
            else:
                lab = "Zbiornik %s<br/>%d gal, samouszczelniający" % (nid[-1], round(gal(F(n, "volume_l"))))
            names[nid] = '[("%s")]:::tank' % lab
        elif nid.startswith("carb"):
            names[nid] = '(["Gaźnik %s"]):::carb' % nid[-1]
        elif nid.startswith("outlet"):
            names[nid] = '["przewód w skrzydle %s"]:::line' % nid[-1]
        elif nid.startswith("pump_inlet"):
            names[nid] = '["ssanie pompy %s"]:::line' % nid[-1]
        else:
            names[nid] = '["%s"]:::line' % ("kolektor ssący przelewu" if nid == "xfer_suction" else "kolektor tłoczący przelewu")
    groups = [("Silnik %d" % n, (["tokyo_L"] if n == 1 else []) + ["main_%d" % n, "outlet_%d" % n, "pump_inlet_%d" % n,
               "carb_%d" % n] + (["tokyo_R"] if n == 4 else [])) for n in range(1, 5)]
    x = ["flowchart LR"] + m[1:]
    # Mermaid układa w LR podgrafy od ostatniego, więc deklarujemy od silnika 4.
    for gi, (title, ids) in reversed(list(enumerate(groups))):
        m.append('  subgraph G%d["%s"]' % (gi, title))
        m.append("    direction TB")
        for nid in ids:
            m.append("    %s%s" % (nid, names[nid]))
        m.append("  end")
    # Osobny schemat przelewu (mechanik): kolektory i zawory do zbiorników.
    for nid in ["main_%d" % n for n in range(1, 5)] + ["xfer_suction", "xfer_discharge"]:
        x.append("  %s%s" % (nid, names[nid]))
    for l in links:
        lid = str(F(l, "id"))
        a, b = F(l, "from"), F(l, "to")
        if lid.startswith("xfer_from"):
            x.append('  %s -- "zawór Z %s" --> %s' % (a, lid[-1], b))
        elif lid.startswith("xfer_to"):
            x.append('  %s -- "zawór DO %s" --> %s' % (a, lid[-1], b))
        elif lid == "xfer_pump":
            x.append('  %s == "pompa przelewu (el.)" ==> %s' % (a, b))
        elif lid == "xfer_hand_pump":
            x.append('  %s == "pompa ręczna" ==> %s' % (a, b))
        elif lid == "xfer_relief":
            x.append('  %s -. "nadmiarowy %d kPa" .-> %s' % (a, F(l, "cracking_kpa"), b))
    for l in links:
        lid = str(F(l, "id"))
        if lid.startswith("xfer"):
            continue
        k = F(l, "kind")
        a, b = F(l, "from"), F(l, "to")
        if lid.startswith("booster_pump"):
            lab = "booster (el.)"
        elif lid.startswith("shutoff"):
            lab = "zawór odcinający (el., %d s)" % F(l, "travel_time_s")
        elif lid.startswith("engine_pump"):
            lab = "pompa silnikowa"
        elif lid.startswith("pump_relief"):
            m.append('  %s -. "nadmiarowy %d kPa" .-> %s' % (a, F(l, "cracking_kpa"), b))
            continue
        elif lid.endswith("_drain"):
            lab = "zawór spływu Tokyo"
        else:
            lab = FL_KIND[k]
        m.append('  %s -- "%s" --> %s' % (a, lab, b))

    rows = []
    for l in links:
        k = F(l, "kind")
        extra = []
        if k == 4:
            extra.append("ciśnienie %d kPa" % F(l, "head_kpa"))
            if F(l, "bypass_conductance"):
                extra.append("przepuszcza, gdy stoi")
        if k == 3:
            extra.append("otwiera przy %d kPa" % F(l, "cracking_kpa"))
        if F(l, "travel_time_s"):
            extra.append("przestawia się %d s" % F(l, "travel_time_s"))
        if F(l, "normally_open") is False:
            extra.append("normalnie zamknięty")
        rows.append("| `%s` | %s | %s → %s | %s | `%s` | `%s` |" % (
            F(l, "id"), FL_KIND[k], F(l, "from"), F(l, "to"), ", ".join(extra) or "-",
            F(l, "control") or "-", F(l, "drive") or "-"))
    node_rows = ["| `%s` | %s | %.1f L (%.0f gal) | %s |" % (F(n, "id"), NODE_KIND[F(n, "kind")], F(n, "volume_l"),
                 gal(F(n, "volume_l")), F(n, "zone")) for n in nodes]
    return "\n".join([
        "# Instalacja paliwowa B-17F",
        "",
        "> Plik generowany przez `tools/gen_systems_docs.py` z tych samych danych co symulacja",
        "> (`tools/gen_systems_data.py`). Nie edytuj ręcznie. Liczby to `HIST-TODO` wg AN 01-20EF-1.",
        "",
        "## Schemat",
        "",
        "### Zasilanie silników",
        "",
        "Żółte: zbiorniki. Szare: odcinki przewodów (mają małą objętość, więc mogą się opróżnić albo",
        "zapowietrzyć). Zielone: gaźniki, z których silnik bierze paliwo. Linia przerywana: zawór",
        "nadmiarowy, który zawraca nadmiar paliwa z powrotem na ssanie pompy.",
        "",
        "```mermaid",
        "\n".join(m),
        "```",
        "",
        "### Przelew paliwa (stanowisko mechanika)",
        "",
        "Wszystkie zawory przelewu są normalnie zamknięte. Żeby przelać paliwo, otwierasz zawór „Z”",
        "zbiornika, z którego bierzesz, i zawór „DO” zbiornika, do którego lejesz, potem włączasz",
        "pompę. Zawór nadmiarowy chroni przewody, gdy zawór „DO” zostanie zamknięty przy pracującej pompie.",
        "",
        "```mermaid",
        "\n".join(x),
        "```",
        "",
        "## Jak to działa",
        "",
        "Każdy silnik ma własną drogę: **zbiornik główny → booster → przewód w skrzydle → zawór",
        "odcinający → pompa silnikowa → gaźnik**.",
        "",
        "1. **Booster** to elektryczna pompa w zbiorniku. Daje ok. 7 PSI ciśnienia na przewodzie, żeby",
        "   paliwo nie wrzało w przewodach na dużej wysokości. Wyłączony przepuszcza paliwo obok siebie.",
        "2. **Zawór odcinający** ma silnik elektryczny i przestawia się ok. 4 s. Bez prądu zostaje tam,",
        "   gdzie był. Zamknięty odcina silnik: ten dopala paliwo z przewodów i gaśnie po kilku sekundach.",
        "3. **Pompa silnikowa** jest napędzana przez silnik, więc przy niskich obrotach daje mało.",
        "   Zawór nadmiarowy zawraca nadmiar na ssanie i trzyma ok. 14 PSI przed gaźnikiem.",
        "4. **Zbiorniki Tokyo** w końcówkach skrzydeł spływają zaworem do zbiorników 1 i 4. Nie mają",
        "   wskaźnika: ile w nich zostało, wie tylko mechanik z obliczeń.",
        "5. **Przelew**: mechanik otwiera zawór „z” jednego zbiornika i „do” drugiego, potem włącza",
        "   pompę elektryczną (ok. 14 gal/min) albo pompuje ręcznie (wolniej). Pełny zbiornik więcej nie przyjmie.",
        "",
        "## Fizyka, którą widać w grze",
        "",
        "- **Korek parowy**: ciśnienie wrzenia paliwa rośnie z temperaturą, a ciśnienie powietrza maleje",
        "  z wysokością. Wysoko, z ciepłym paliwem i bez boostera przewód się zapowietrza, pompa łapie",
        "  parę i silnik się dławi. Z boosterem pracuje normalnie.",
        "- **Przeciążenie ujemne i ślizg** odsłaniają wylot zbiornika: silnik krztusi się na chwilę.",
        "- **Przestrzelina**: zbiornik samouszczelniający zasklepia małą dziurę (do ok. 400-500 mm²)",
        "  w ok. 20-35 s, na mrozie wolniej, a po kilku trafieniach gorzej. Większa dziura cieknie dalej.",
        "  Wyciek to zdarzenie z miejscem i natężeniem, z którego korzystają efekty wizualne.",
        "- **Wskaźniki**: manometry paliwa 1-4 i jeden paliwomierz z przełącznikiem zbiornika 1-4",
        "  (działa tylko z prądem).",
        "",
        "## Zbiorniki i przewody",
        "",
        "| Element | Rodzaj | Objętość | Strefa |",
        "|---|---|---|---|",
    ] + node_rows + [
        "",
        "## Pompy i zawory",
        "",
        "| Element | Rodzaj | Skąd → dokąd | Dane | Przełącznik | Napęd |",
        "|---|---|---|---|---|---|",
    ] + rows + [""]), "\n".join(m) + "\n%%SPLIT%%\n" + "\n".join(x)


# --- Olej i turbo ---------------------------------------------------------

OIL_LABELS = {
    "tank": "Zbiornik oleju<br/>%d L, rezerwa chorągiewkowania na dnie",
    "pump_inlet": "ssanie pompy", "gallery": "Magistrala silnika<br/>(manometr OIL PSI)",
    "turbo_regulator": "Regulator turbo<br/>(siłownik zaworu upustowego)",
    "sump": "Karter", "cooler": "Chłodnica oleju<br/>(klapka termostatyczna)",
}


def oil_md():
    net = g.oil(0)
    nodes, links = F(net, "nodes"), F(net, "links")
    m = ["flowchart LR"]
    m.append("  classDef tank fill:#fde68a,stroke:#b45309,color:#111,stroke-width:2px")
    m.append("  classDef line fill:#e5e7eb,stroke:#374151,color:#111")
    m.append("  classDef use fill:#bbf7d0,stroke:#15803d,color:#111")
    for n in nodes:
        nid = str(F(n, "id"))
        lab = OIL_LABELS[nid] % F(n, "volume_l") if "%d" in OIL_LABELS[nid] else OIL_LABELS[nid]
        if F(n, "kind") == 0:
            m.append('  %s[("%s")]:::tank' % (nid, lab))
        elif nid == "turbo_regulator":
            m.append('  %s(["%s"]):::use' % (nid, lab))
        else:
            m.append('  %s["%s"]:::line' % (nid, lab))
    m.append('  feather(["Pompa chorągiewkowania (el.)<br/>bierze olej z rezerwy"]):::use')
    m.append('  tank -. "dno zbiornika" .-> feather')
    m.append('  governor(["Regulator śmigła"]):::use')
    labels = {"supply": "rura ssąca nad rezerwą", "pressure_pump": "pompa ciśnieniowa", "bearings": "łożyska",
              "prop_governor": "", "turbo_regulator_line": "", "turbo_regulator_bleed": "spływ",
              "scavenge_pump": "pompa odsysająca", "cooler_core": "rdzeń chłodnicy"}
    for l in links:
        lid = str(F(l, "id"))
        a, b = F(l, "from"), F(l, "to")
        if F(l, "kind") == 3:
            m.append('  %s -. "%s %d kPa" .-> %s' % (a, "nadmiarowy" if lid == "relief" else "obejście zimnego oleju",
                                                     F(l, "cracking_kpa"), b))
        elif lid == "prop_governor":
            m.append("  gallery --> governor")
            m.append("  governor --> sump")
        elif labels.get(lid):
            m.append('  %s -- "%s" --> %s' % (a, labels[lid], b))
        else:
            m.append("  %s --> %s" % (a, b))
    t = []
    t.append("flowchart LR")
    t.append("  classDef io fill:#fde68a,stroke:#b45309,color:#111")
    t.append("  classDef part fill:#e5e7eb,stroke:#374151,color:#111")
    t.append('  lever(["Dźwignia turbo<br/>na postumencie"]):::io --> reg["Regulator olejowy"]:::part')
    t.append('  oil(["Olej z magistrali<br/>(lepkość = szybkość)"]):::io --> reg')
    t.append('  reg -- "siłownik" --> wg["Zawór upustowy"]:::part')
    t.append('  exh(["Spaliny<br/>(przepustnica × obroty)"]):::io --> turb["Turbina"]:::part')
    t.append('  wg -- "ile spalin omija turbinę" --> turb')
    t.append('  turb --> comp["Sprężarka"]:::part')
    t.append('  comp --> ic["Intercooler<br/>(klapki el.)"]:::part')
    t.append('  ic --> carb(["Gaźnik<br/>CARB AIR °C"]):::io')
    t.append('  comp -. "spręż mierzony" .-> reg')
    return "\n".join([
        "# Instalacja olejowa i turbosprężarki B-17F",
        "",
        "> Plik generowany przez `tools/gen_systems_docs.py` z tych samych danych co symulacja",
        "> (`tools/gen_systems_data.py`). Nie edytuj ręcznie. Liczby to `HIST-TODO` wg AN 01-20EF-1.",
        "",
        "## Olej (jedna instalacja na silnik, tu silnik 1)",
        "",
        "Żółte: zbiorniki (zbiornik w gondoli i karter). Szare: odcinki przewodów. Zielone: odbiorniki",
        "ciśnienia. Linia przerywana: zawory nadmiarowe i pobór rezerwy przez pompę chorągiewkowania.",
        "",
        "```mermaid",
        "\n".join(m),
        "```",
        "",
        "## Jak to działa",
        "",
        "1. **Suchy karter**: olej jest w zbiorniku w gondoli, a nie w silniku. Pompa ciśnieniowa",
        "   (napędzana silnikiem) tłoczy go do magistrali: łożyska, regulator śmigła, regulator turbo.",
        "   Z karteru pompa odsysająca (większa) zwraca go przez chłodnicę do zbiornika.",
        "2. **Zawór nadmiarowy** trzyma ok. 75 psi. **Lepkość** zależy od temperatury: zimny olej płynie",
        "   słabo, więc ciśnienie jest wysokie (ok. 120 psi przy 10 °C), a gorący daje ciśnienie niższe",
        "   (ok. 57 psi przy 105 °C). Zimny, gęsty olej omija rdzeń chłodnicy zaworem obejściowym.",
        "3. **Rezerwa chorągiewkowania**: rura ssąca silnika wystaje nad dno zbiornika. Gdy olej wycieka,",
        "   silnik traci ciśnienie (i po ok. minucie się zaciera), ale ok. 10 L na dnie zostaje dla",
        "   elektrycznej pompy chorągiewkowania. Śmigło da się więc zachorągiewkować po utracie oleju.",
        "4. **Rozcieńczanie** (przełączniki ROZCIEŃCZ na tablicy): przed wyłączeniem silnika na mrozie",
        "   wpuszcza się paliwo do oleju, ok. 1 gal/min. Rzadszy olej ułatwia rozruch następnego dnia;",
        "   paliwo odparowuje, gdy olej jest gorący (ok. pół godziny lotu). Za dużo paliwa = za rzadki olej.",
        "5. **Klapka chłodnicy oleju** działa samoczynnie: domyka się, gdy olej jest zimny (poniżej ok. 70 °C).",
        "",
        "## Turbosprężarka i regulator olejowy",
        "",
        "```mermaid",
        "\n".join(t),
        "```",
        "",
        "- W B-17F regulator turbo jest **olejowy**: dźwignia ustala zadany spręż, a siłownik zasilany",
        "  olejem z silnika przestawia zawór upustowy. Ciepły olej: siłownik nadąża w ułamku sekundy.",
        "- **Zimny olej** (po długim locie w mrozie): siłownik jest ociężały. Gwałtowne pchnięcie",
        "  przepustnicy daje więcej spalin, a zawór upustowy jeszcze jest przymknięty, więc doładowanie",
        "  skacze ponad zadane (w teście: 59 zamiast 46 inHg na 6000 m) i opada przez kilkanaście sekund.",
        "  Grozi to nadmiernymi obrotami turbiny. Dlatego na zimnym oleju przepustnicą rusza się łagodnie.",
        "- **Bez ciśnienia oleju** sprężyna otwiera zawór upustowy: silnik traci doładowanie, na 7000 m",
        "  spada z ok. 42 do ok. 12 inHg.",
        "- **Intercooler** chłodzi powietrze za sprężarką. Klapki otwarte = chłodniej (mniej detonacji przy",
        "  dużym doładowaniu), zamknięte = cieplej (ochrona przed oblodzeniem gaźnika). Gorące powietrze",
        "  gaźnika (powyżej 38 °C) przy dużym doładowaniu podnosi temperaturę głowic (detonacja).",
        "",
        "## Wskaźniki i przełączniki",
        "",
        "| Na tablicy | Skąd wartość |",
        "|---|---|",
        "| OIL PSI 1-4 | ciśnienie w magistrali silnika |",
        "| temperatura oleju 1-4 | olej w silniku (grzanie od głowic, chłodnica) |",
        "| CARB AIR | powietrze za intercoolerem silnika 1 |",
        "| ROZCIEŃCZ 1-4 | zawór paliwa do oleju |",
        "| INTERC. 1-4 | klapki intercoolerów |",
        "| (mechanik, później) ilość oleju `oil_qty_gal/<i>` | zbiornik oleju |",
        "",
    ]), "\n".join(m) + "\n%%SPLIT%%\n" + "\n".join(t)


HYD_LABELS = {
    "reservoir": "Zbiornik płynu<br/>%.1f L",
    "pump_inlet": "Ssanie pompy", "pump_out": "Tłoczenie pomp",
    "accumulator": "AKUMULATOR<br/>%.0f L, gaz %.0f psi",
    "brake_L": "Cylinder hamulca<br/>koła L", "brake_R": "Cylinder hamulca<br/>koła P",
    "cowl_line_L": "Przewód osłon<br/>skrzydło L", "cowl_line_R": "Przewód osłon<br/>skrzydło P",
}
VAC_LABELS = {
    "filter": "Filtr powietrza<br/>(kabina)", "manifold": "Kolektor ssania<br/>(za tablicą)",
    "line_2": "Przewód do pompy 2<br/>(skrzydło L)", "line_3": "Przewód do pompy 3<br/>(skrzydło P)",
    "out_2": "Wylot pompy 2<br/>(odolejacz)", "out_3": "Wylot pompy 3<br/>(odolejacz)",
    "pressure": "Kolektor ciśnienia<br/>odladzaczy",
    "boots_wing_L": "Odladzacze<br/>skrzydło L", "boots_wing_R": "Odladzacze<br/>skrzydło P",
    "boots_tail": "Odladzacze<br/>usterzenie",
}


def _flow(net, labels, link_text, extra=(), tanks=(), uses=("brake", "boots")):
    nodes, links = F(net, "nodes"), F(net, "links")
    m = ["flowchart LR"]
    m.append("  classDef tank fill:#fde68a,stroke:#b45309,color:#111,stroke-width:2px")
    m.append("  classDef line fill:#e5e7eb,stroke:#374151,color:#111")
    m.append("  classDef use fill:#bbf7d0,stroke:#15803d,color:#111")
    m.append("  classDef amb fill:#bfdbfe,stroke:#1d4ed8,color:#111")
    for n in nodes:
        nid = str(F(n, "id"))
        lab = labels[nid]
        k = F(n, "kind")
        if nid == "accumulator":
            lab = lab % (F(n, "volume_l"), F(n, "precharge_kpa") / g.PSI)
        elif "%" in lab:
            lab = lab % F(n, "volume_l")
        if k in (0, 2) or nid.startswith(tuple(tanks) or ("\0",)):
            m.append('  %s[("%s")]:::tank' % (nid, lab))
        elif nid.startswith(tuple(uses)):
            m.append('  %s(["%s"]):::use' % (nid, lab))
        else:
            m.append('  %s["%s"]:::line' % (nid, lab))
    if any(F(l, "to") == "ambient" for l in links):
        m.append('  ambient(["Otoczenie<br/>za burtą"]):::amb')
    for l in links:
        lid = str(F(l, "id"))
        a, b = F(l, "from"), F(l, "to")
        txt = link_text(lid, l)
        if txt is None:
            continue
        dashed = F(l, "kind") in (2, 3)
        if dashed:
            m.append('  %s -. "%s" .-> %s' % (a, txt, b) if txt else "  %s -.-> %s" % (a, b))
        else:
            m.append('  %s -- "%s" --> %s' % (a, txt, b) if txt else "  %s --> %s" % (a, b))
    m += list(extra)
    return "\n".join(m)


def hydraulics_md():
    hyd = g.hydraulic()

    def hl(lid, l):
        if lid == "electric_pump":
            return "pompa elektryczna<br/>wyłącznik 600/800 psi"
        if lid == "hand_pump":
            return "pompa ręczna"
        if lid == "pump_relief":
            return "nadmiarowy %.0f psi" % (F(l, "cracking_kpa") / g.PSI)
        if lid == "check_valve":
            return "zwrotny"
        if lid.startswith("brake_valve"):
            return "zawór dozujący<br/>(pedał, postojowy)"
        if lid.startswith("brake_return"):
            return "powrót po puszczeniu"
        if lid.startswith("cowl_supply"):
            return ""
        if lid.startswith("cowl_"):
            return "zawór i siłownik<br/>osłon %s" % lid[-1]
        return ""
    vac = g.vacuum()

    def vl(lid, l):
        if lid == "inlet":
            return "otwarty do kabiny"
        if lid.startswith("gyro"):
            return "dysze żyroskopu<br/>%s" % ("horyzontu" if "horizon" in lid else "kursu")
        if lid == "suction_relief":
            return "regulator ssania %.0f inHg" % (F(l, "cracking_kpa") / g.INHG)
        if lid == "select_2":
            return "zawór wyboru: 2"
        if lid == "select_3":
            return "zawór wyboru: 3"
        if lid.startswith("pump_"):
            return "pompa silnika %s" % lid[-1]
        if lid.startswith("separator"):
            return ""
        if lid == "overboard":
            return "odladzanie wył.: za burtę"
        if lid == "pressure_relief":
            return "nadmiarowy %.0f psi" % (F(l, "cracking_kpa") / g.PSI)
        if lid.startswith("inflate"):
            return "rozdzielacz: pompuj"
        if lid.startswith("deflate"):
            return "wysysanie"
        return ""
    mh = _flow(hyd, HYD_LABELS, hl)
    mv = _flow(vac, VAC_LABELS, vl)
    return "\n".join([
        "# Hydraulika, podciśnienie i odladzanie B-17F",
        "",
        "> Plik generowany przez `tools/gen_systems_docs.py` z tych samych danych co symulacja",
        "> (`tools/gen_systems_data.py`). Nie edytuj ręcznie. Liczby to `HIST-TODO` wg AN 01-20EF-1.",
        "",
        "## Hydraulika: hamulce i osłony silników",
        "",
        "Żółte: zbiornik i akumulator. Szare: przewody. Zielone: cylindry hamulców. Linia przerywana:",
        "zawory zwrotne i nadmiarowe.",
        "",
        "```mermaid",
        mh,
        "```",
        "",
        "## Jak działa hydraulika",
        "",
        "1. **Akumulator** to butla z poduszką gazu (azot ok. 400 psi) oddzieloną od płynu. Pompa",
        "   wtłacza płyn i ściska gaz; potem gaz oddaje ciśnienie, nawet gdy pompa stoi.",
        "2. **Pompa elektryczna** ma wyłącznik ciśnieniowy: włącza się poniżej ok. 600 psi i wyłącza",
        "   powyżej 800 psi. Słychać ją i widać na amperomierzu (ok. 35 A). Przełącznik POMPA HYD:",
        "   automat albo wyłączona. **Pompa ręczna** (POMPA RĘCZ.) tłoczy wolniej, bez prądu.",
        "3. **Hamulce**: pedał ustawia zawór dozujący, który trzyma w cylindrze ciśnienie",
        "   proporcjonalne do nacisku; puszczony pedał wypuszcza płyn z powrotem do zbiornika.",
        "   Siła hamowania kół wynika z ciśnienia w cylindrze, nie z pedału. Każde hamowanie zużywa",
        "   trochę płynu z akumulatora: z pompą to bez znaczenia, bez pompy zostaje kilka pełnych",
        "   hamowań (w teście: 4), potem hamulce słabną. Hamulec postojowy też trzyma ciśnienie",
        "   z akumulatora.",
        "4. **Osłony silników** (cowl flaps): dźwignia OSŁ ustawia położenie zadane, a siłownik",
        "   przesuwa osłony tylko wtedy, gdy przepływa przez niego płyn (pełny ruch ok. 11 s).",
        "   Bez ciśnienia osłony stoją tam, gdzie były: przy zamkniętych na wznoszeniu silnik",
        "   się przegrzewa.",
        "5. **Wyciek** (przestrzelony przewód): czerwony płyn ucieka (zdarzenie dla efektów),",
        "   akumulator traci ciśnienie, pompa pracuje bez przerwy, aż opróżni zbiornik.",
        "",
        "## Podciśnienie i odladzacze",
        "",
        "```mermaid",
        mv,
        "```",
        "",
        "## Jak działa podciśnienie i odladzanie",
        "",
        "1. **Pompy podciśnienia** są napędzane silnikami 2 i 3. Przełącznik PODCIŚN. 2/3 wybiera,",
        "   która ssie z kolektora żyroskopów. Powietrze z kabiny wpada przez filtr i dysze żyroskopów",
        "   (horyzont, żyrokompas) i kręci ich wirniki. Regulator trzyma ok. 4 inHg (SUCTION).",
        "2. **Utrata ssania** (stojący silnik wybranej pompy, przestrzelony kolektor): wskaźnik spada,",
        "   a żyroskopy powoli tracą obroty i zaczynają dryfować. Wtedy przełącza się pompę.",
        "   W teście: przelot 4,3 inHg, po zatrzymaniu silnika 2 spada do zera, po przełączeniu",
        "   na pompę 3 znowu 4,3 inHg. Dziura 400 mm² w kolektorze: ok. 0,1 inHg.",
        "3. **Odladzacze** (ODLADZ.): wylot pomp zamiast za burtę idzie do kolektora ciśnienia,",
        "   a rozdzielacz pompuje po kolei gumowe odladzacze skrzydła L, P i usterzenia (po 8 s",
        "   w cyklu 40 s, ok. 8-11 psi na wskaźniku DE-ICER). Napompowana guma kruszy lód grubszy",
        "   niż ok. 1,5 mm. Po pompowaniu odladzacze są wysysane do kolektora ssania (przylegają",
        "   do skrzydła), więc wskaźnik SUCTION na chwilę opada.",
        "4. **Lód** narasta z intensywnością oblodzenia (`UtilityCoupling.icing_rate_mm_min`, później",
        "   z pogody) i zwiększa opór; napompowane odladzacze też trochę go zwiększają. W teście",
        "   2 minuty oblodzenia to 4 mm lodu i ok. 1000 N oporu więcej (80 m/s, 4000 m);",
        "   jeden cykl odladzaczy zostawia 0,3 mm.",
        "",
        "## Wskaźniki i przełączniki",
        "",
        "| Na tablicy | Skąd wartość |",
        "|---|---|",
        "| HYD PSI, BRAKE PSI | akumulator hydrauliczny |",
        "| SUCTION | kolektor ssania żyroskopów |",
        "| DE-ICER | kolektor ciśnienia odladzaczy |",
        "| POMPA HYD, POMPA RĘCZ. | wyłącznik pompy elektrycznej, pompa ręczna |",
        "| PODCIŚN. 2/3 | zawór wyboru pompy podciśnienia |",
        "| ODLADZ. | zawór odladzaczy i rozdzielacz |",
        "| OSŁ 1-4 | zadane położenie osłon (faktyczne z siłowników) |",
        "| pedały hamulców, POSTOJ. | zawory dozujące hamulców |",
        "",
    ]), mh + "\n%%SPLIT%%\n" + mv


O2_GROUP_NAMES = {"nose": "nos", "cockpit": "kabina pilotów", "radio": "przedział radiowy", "aft": "kadłub tylny"}


def oxygen_md():
    net = g.oxygen()
    labels = {"filler": "Zawór napełniania<br/>(z ziemi)"}
    for gname, _, _ in g.O2_GROUPS:
        n = sum(1 for st in g.STATIONS if st[1] == gname)
        labels["cylinders_" + gname] = "Butle: %s<br/>%.0f L, %.0f psi" % (O2_GROUP_NAMES[gname], g.O2_L_PER_STATION * n,
                                                                         g.O2_PSI_FULL)
    for st, _, _, _ in g.STATIONS:
        labels["line_" + st] = "Regulator: %s" % STATION[st]

    def ol(lid, l):
        return "zwrotny" if lid.startswith("fill_") else ""
    m = _flow(net, labels, ol, tanks=("cylinders",), uses=("line_",))
    return "\n".join([
        "# Instalacja tlenowa B-17F",
        "",
        "> Plik generowany przez `tools/gen_systems_docs.py` z tych samych danych co symulacja",
        "> (`tools/gen_systems_data.py`). Nie edytuj ręcznie. Liczby to `HIST-TODO` wg AN 01-20EF-1.",
        "",
        "## Schemat",
        "",
        "Żółte: grupy butli niskociśnieniowych (ok. 400 psi). Zielone: regulatory na stanowiskach.",
        "Szare: zawór napełniania. Linia przerywana: zawory zwrotne od wspólnego zaworu napełniania.",
        "",
        "```mermaid",
        m,
        "```",
        "",
        "## Jak to działa",
        "",
        "1. **Niezależne grupy**: każda grupa butli zasila swoje stanowiska. Zawory zwrotne łączą je",
        "   tylko z zaworem napełniania, więc przestrzał jednej grupy nie opróżnia pozostałych.",
        "   W teście dziura 30 mm² w butlach kadłuba tylnego opróżnia je w ok. 24 s, strzelec ogonowy",
        "   traci przytomność po kilku minutach, a pilot dalej ma 405 psi.",
        "2. **Regulator na żądanie (A-12/A-14)** daje tlen tylko przy wdechu. AUTO-MIX dodaje",
        "   powietrze, tym mniej, im wyżej (na 25 000 ft ok. połowa wdechu to tlen); wyłączony daje",
        "   100% tlenu i zużywa ok. 2,3 razy więcej. EMERGENCY: lekkie nadciśnienie w masce.",
        "3. **Ciągły przepływ (A-8B)**: przepływ ustawia się gałką wysokości i płynie także między",
        "   wdechami. W spoczynku marnuje tlen (3,0 zamiast 1,3 L/min na 25 000 ft), przy wysiłku",
        "   nie nadąża za oddechem.",
        "4. **Oddech**: wentylacja rośnie z wysiłkiem (8 -> 30 L/min). 10 osób w spoczynku na",
        "   25 000 ft zużywa ok. 13 L/min tlenu, co daje zapas na ok. 7,5 h.",
        "5. **Niedotlenienie**: tlen we wdechu -> tlen w pęcherzykach -> wysycenie krwi (SpO2)",
        "   z bezwładnością. Poniżej 90% postać jest upośledzona, poniżej 70% traci przytomność,",
        "   po kilku minutach poniżej 55% umiera. Bez tlenu: 25 000 ft ok. 3 min (z wysiłkiem",
        "   ok. 1 min), 35 000 ft ok. 50 s. Na 10 000 ft SpO2 ok. 94%.",
        "6. **Zamarzanie maski**: wilgoć oddechu zamarza poniżej ok. −20 °C; przy −40 °C po ok.",
        "   pół godzinie lód dławi przepływ. Zgniecenie maski dłonią kruszy lód.",
        "7. **Butla przenośna A-4** przy chodzeniu po samolocie: przy wysiłku na 25 000 ft",
        "   starcza na ok. 7 min. Napełnia się z gniazda dowolnego stanowiska.",
        "",
        "## Wskaźniki i sterowanie",
        "",
        "| Wartość | Skąd |",
        "|---|---|",
        "| OXYGEN PSI (piloci), O2 PSI (nawigator), `oxy_psi/<stanowisko>` | przewód stanowiska |",
        "| FLOW / O2 FLOW, `oxy_flow/<stanowisko>` | mrugacz regulatora (wdech) |",
        "| `spo2/<stanowisko>` | wysycenie krwi członka załogi |",
        "| `oxy/<st>/mask`, `automix`, `emergency`, `refill` | maska, AUTO-MIX, EMERGENCY, napełnianie butli |",
        "",
    ]), m


ZONE_NAMES = {
    "cockpit": "kabina pilotów", "nose": "nos", "radio_room": "przedział radiowy", "waist": "kadłub (strzelcy burtowi)",
    "tail": "ogon", "bomb_bay": "komora bombowa", "ball_turret": "wieżyczka kulowa", "top_turret": "wieżyczka górna",
    "wing_center": "centropłat", "wing_L_inner": "skrzydło L wewn.", "wing_R_inner": "skrzydło P wewn.",
    "wing_L_outer": "skrzydło L zewn.", "wing_R_outer": "skrzydło P zewn.", "wing_L_tip": "końcówka L (Tokyo)",
    "wing_R_tip": "końcówka P (Tokyo)",
}
for _i in range(1, 5):
    ZONE_NAMES["nacelle_%d" % _i] = "gondola %d" % _i
INTERIOR = {"cockpit", "nose", "radio_room", "waist", "tail", "bomb_bay", "ball_turret", "top_turret"}


def fire_md():
    zones = {}

    def add(z, what):
        zones.setdefault(str(z), set()).add(what)
    for net in [g.fuel()] + [g.oil(i) for i in range(4)] + [g.hydraulic(), g.vacuum(), g.oxygen()]:
        fl = {0: "paliwo", 1: "olej", 2: "płyn hydr.", 3: "tlen", 4: "", 5: "alkohol"}[F(net, "fluid")]
        for n in F(net, "nodes"):
            if fl:
                add(F(n, "zone"), ("zbiornik paliwa" if fl == "paliwo" and F(n, "kind") == 0 else fl))
    el = g.electrical()
    for k in ("buses", "links", "loads", "sources"):
        for e in F(el, k):
            add(F(e, "zone"), "kable/odbiorniki")
    rows = []
    for z in sorted(zones, key=lambda x: (x in INTERIOR, x)):
        src = "gorące kolektory i turbo (pracujący silnik), łuki" if z.startswith("nacelle") else "łuki, pocisk zapalający"
        rows.append("| %s | %s | %s | %s |" % (ZONE_NAMES.get(z, z), "wnętrze" if z in INTERIOR else "zewnątrz",
                                            ", ".join(sorted(zones[z])), src))
    m = "\n".join([
        "flowchart LR",
        "  classDef io fill:#fde68a,stroke:#b45309,color:#111",
        "  classDef st fill:#fecaca,stroke:#b91c1c,color:#111",
        "  classDef out fill:#bbf7d0,stroke:#15803d,color:#111",
        '  leak(["Wycieki w strefie<br/>paliwo > alkohol > hydr. > olej"]):::io --> mist["Palna mgiełka<br/>(rozwiewana pędem powietrza)"]:::st',
        '  hot(["Gorąca gondola<br/>pracujący silnik"]):::io --> ign["Zapłon<br/>(ok. 1,5 s źródła)"]:::st',
        '  arc(["Łuk ze zwarcia"]):::io --> ign',
        '  inc(["Pocisk zapalający"]):::io --> ign',
        '  nb(["Ogień w sąsiedniej strefie"]):::io --> ign',
        "  mist --> ign",
        '  ign --> fire["OGIEŃ<br/>intensywność 0..1"]:::st',
        "  mist -- \"karmi\" --> fire",
        '  o2(["Wyciek tlenu"]):::io -- "szybciej" --> fire',
        '  speed(["Prędkość > 105 m/s"]):::io -. "zdmuchuje słaby" .-> fire',
        '  co2(["Gaśnica CO2"]):::io -. "gasi, 20 s bez zapłonu" .-> fire',
        '  fire -- "dawka ciepła" --> burn["Przepalenia<br/>kable OPEN, przewody LEAK"]:::out',
        '  burn -- "nowe wycieki" --> leak',
        '  inc -- "pary > 50% zbiornika" --> boom["Wybuch zbiornika"]:::out',
        '  fire -- "pary w zbiorniku strefy" --> boom',
        '  fire --> fx(["Efekty: płomień, dym,<br/>kapiące krople, iskry"]):::out',
    ])
    return "\n".join([
        "# Ogień i gaszenie B-17F",
        "",
        "> Plik generowany przez `tools/gen_systems_docs.py`. Tabela stref pochodzi z tych samych danych",
        "> co symulacja; liczby to `HIST-TODO`.",
        "",
        "## Jak powstaje i gaśnie ogień",
        "",
        "```mermaid",
        m,
        "```",
        "",
        "1. **Mgiełka**: wycieki z instalacji w strefie dają palną mgiełkę (paliwo pali się najłatwiej,",
        "   olej silnikowy najtrudniej). Na zewnątrz pęd powietrza rozwiewa ją w kilka sekund, w kabinie",
        "   zostaje dłużej. Mały wyciek przy dużej prędkości może się nie utrzymać.",
        "2. **Zapłon** wymaga mgiełki i źródła przez ok. 1,5 s: gorące kolektory i turbo pracującego",
        "   silnika (stygną ok. minuty po wyłączeniu), łuk ze zwarcia pod napięciem, pocisk zapalający,",
        "   ogień w sąsiedniej strefie. W kabinie pali się też wyposażenie (obicia, smar).",
        "3. **Ogień** rośnie, dopóki ma czym się karmić; wyciek tlenu przyspiesza go ok. 2-3 razy.",
        "   Bez paliwa gaśnie w kilka sekund. W teście: przestrzelony przewód gaźnika silnika 3 zapala się",
        "   po 2,5 s; po odcięciu paliwa (zawór, booster, chorągiewka) ogień gaśnie po ok. 9 s.",
        "4. **Nurkowanie**: powyżej ok. 105 m/s słaby ogień na zewnątrz zostaje zdmuchnięty (w teście",
        "   mały wyciek: 0,75 przy 75 m/s, 0,10 przy 125 m/s).",
        "5. **Przepalenia**: ogień zbiera dawkę ciepła i co kilkadziesiąt sekund przepala kolejny element",
        "   strefy: kabel (przerwa) albo przewód (nowy wyciek, który karmi ogień). Tak powstaje",
        "   „odliczanie” przy pożarze. W teście 2 minuty pożaru gondoli przepalają 4 elementy.",
        "6. **Wybuch par**: pocisk zapalający albo ogień przy zbiorniku, w którym pary zajmują ponad",
        "   połowę objętości, rozrywa go. Pusty zbiornik jest groźniejszy od pełnego.",
        "7. **Gaśnice**: stałe butle CO2 silników (2 butle, przyciski `fire/co2_<n>`, HIST-TODO czy F je",
        "   miał) i ręczne (`FireZones.extinguish`). CO2 zbija płomień i przez 20 s nie pozwala na zapłon;",
        "   jeśli paliwo dalej cieknie na gorący silnik, ogień wraca. Najpierw odciąć paliwo.",
        "",
        "## Strefy",
        "",
        "| Strefa | Gdzie | Co może się palić / przepalić | Źródła zapłonu |",
        "|---|---|---|---|",
    ] + rows + [
        "",
        "## Zdarzenia dla efektów",
        "",
        "`fire_zone_changed` (strefa, intensywność, położenie), `arc_started` / `arc_stopped`,",
        "`fire_burn_through`, `tank_explosion`, `extinguisher` oraz wycieki `leak_*`. `AircraftNode`",
        "przekazuje je do `AircraftFx` (płomień, dym, kapiące krople, łuk, wybuch CO2).",
        "",
    ]), m


STEP_TXT = {"say": "meldunek", "set": "przełącznik", "press": "przycisk", "engine": "dźwignia silnika",
            "wait": "czekaj", "stop_if": "sprawdź", "read": "odczyt", "oxy_check": "kontrola tlenu"}
ENGINE_FIELD = {"throttle": "gaz", "feather": "chorągiewka", "mixture": "mieszanka (odcięcie)",
                "ignition": "zapłon"}


def _step_label(st):
    do = st["do"]
    if do == "set":
        return "%s = %s" % (st["key"], "wł." if st["value"] >= 0.5 else "wył.") if st["key"] != "fuel/gauge_select" \
            else "selektor wskaźnika na %d" % (int(st["value"]) + 1)
    if do == "press":
        return "naciśnij %s" % st["key"]
    if do == "engine":
        return "%s silnika: %s" % (ENGINE_FIELD[st["field"]], "wł." if st["value"] >= 0.5 else "zamknij / wył.")
    if do == "wait":
        return "czekaj %.0f s" % st["t"]
    if do == "stop_if":
        return "%s %s %g?" % (st["key"], st["op"], st["value"])
    if do == "read":
        return "odczytaj %s -> %s" % (st["key"], st["into"])
    if do == "say":
        return "„%s”" % st["text"]
    return STEP_TXT.get(do, do)


def engineer_md():
    procs = g.procedures()
    fire = procs["engine_fire"]
    lines = ["flowchart TD",
             "  classDef io fill:#fde68a,stroke:#b45309,color:#111",
             "  classDef st fill:#fecaca,stroke:#b91c1c,color:#111",
             "  classDef out fill:#bbf7d0,stroke:#15803d,color:#111",
             '  warn(["Lampka FIRE n na panelu mechanika<br/>(czujnik w gondoli)"]):::io --> s0']
    for i, st in enumerate(fire):
        lab = _step_label(st).replace('"', "'").replace("{n}", "n")
        if st["do"] == "stop_if":
            lines.append('  s%d{"%s"}' % (i, "Lampka FIRE n zgasła?"))
            lines.append('  s%d -- "tak" --> ok(["%s"]):::out' % (i, "Meldunek: zgaszony, koniec") if i == 9 else
                         '  s%d -- "tak" --> ok' % i)
            if i + 1 < len(fire):
                lines.append('  s%d -- "nie" --> s%d' % (i, i + 1))
        else:
            cls = ":::st" if st["do"] in ("press", "engine") else ""
            lines.append('  s%d["%s"]%s' % (i, lab, cls))
            if i + 1 < len(fire):
                lines.append("  s%d --> s%d" % (i, i + 1))
    lines.append('  s%d --> bail(["Przygotować się do skoku"]):::st' % (len(fire) - 1))
    m = "\n".join(lines)
    out = ["# Mechanik pokładowy i procedury B-17F",
           "",
           "> Plik generowany przez `tools/gen_systems_docs.py` z `procedures()` w `tools/gen_systems_data.py`",
           "> (te same dane czyta mechanik AI `sim/crew/flight_engineer.gd`). Kolejność kroków: HIST-TODO",
           "> wg AN 01-20EF-1.",
           "",
           "## Pożar silnika",
           "",
           "```mermaid",
           m,
           "```",
           "",
           "Każdy krok zajmuje człowiekowi swój czas (kolumna „s” niżej), więc od lampki do pierwszej butli",
           "mija ok. 13 s. W teście przestrzelony przewód gaźnika silnika 3: lampka po 2,5 s, mechanik",
           "zamyka paliwo, chorągiewkuje, daje CO2 i melduje „Silnik 3 zgaszony” po ok. 30 s.",
           "Gdy za sterami siedzi człowiek (`hands_on_engine_controls = false`), mechanik nie rusza",
           "dźwigni silnika, tylko melduje pilotowi: „Pilot: chorągiewkować 3”.",
           "",
           "## Co mechanik AI obserwuje",
           "",
           "| Co | Kiedy | Procedura |",
           "|---|---|---|",
           "| Lampka pożaru gondoli `fire_warn/<n>` | od razu, ma pierwszeństwo przed wszystkim | `engine_fire` |",
           "| Wysokość | powyżej 10 000 ft włącza pompy paliwa, poniżej 9 000 ft wyłącza | `boosters_on` / `boosters_off` |",
           "| Prądnica | silnik > 1500 obr./min, a prądnica nie daje prądu przez 10 s | `generator_reset` |",
           "| Paliwo | obchód wskaźnika co 5 min; różnica > 80 gal: przelew z najpełniejszego do najuboższego, koniec przy < 30 gal | `fuel_scan`, `fuel_transfer`, `fuel_transfer_stop` |",
           "| Tlen | powyżej 10 000 ft co 10 min wywołuje załogę przez interkom i melduje, kto nie odpowiada (SpO2 < 80%) | `oxygen_check` |",
           "",
           "Nieprzytomny mechanik (niedotlenienie) nic nie robi. Meldunki to zdarzenia `crew_report`",
           "(interkom, napisy); kontrola tlenu daje też `oxygen_check` z listą stanowisk.",
           "",
           "## Procedury (checklisty)",
           ""]
    for name, steps in procs.items():
        out += ["### `%s`" % name, "", "| # | Krok | s |", "|---|---|---|"]
        for i, st in enumerate(steps):
            txt = _step_label(st)
            if st.get("text") and st["do"] not in ("say", "stop_if"):
                txt += " („%s”)" % st["text"]
            if st["do"] == "stop_if":
                txt = "jeśli %s: „%s”, koniec" % (_step_label(st).rstrip("?"), st.get("text", ""))
            out.append("| %d | %s | %.1f |" % (i + 1, txt.replace("|", "/"), st["t"]))
        out.append("")
    out += ["## Panel mechanika (górny rząd, S8)",
            "",
            "Nad blokami zegarów silników: przyciski stałej instalacji CO2 (`fire/co2_<n>`, pod czerwoną",
            "osłoną) i czerwone lampki pożaru gondoli (`fire_warn/<n>`). Nad blokami FUEL i SYSTEMS: pompa",
            "przelewu (`fuel/transfer_pump`), zawory „z” (`fuel/xfer_from_<n>`) i „do” (`fuel/xfer_to_<n>`),",
            "zawory Tokyo (`fuel/tokyo_L`, `fuel/tokyo_R`) i APU (`elec/apu`).",
            "",
            "## Sieć",
            "",
            "`SystemControls` liczy rewizje i zbiera zmienione klucze: host wysyła `take_changes()`, nowy",
            "gracz dostaje `snapshot()`, klient stosuje `apply()`. Mechanik AI liczy tylko na hoście; jego",
            "ruchy dochodzą do klientów jak każdy przełącznik.",
            ""]
    text = "\n".join(out)
    for k, v in (("{n}", "n"), ("{a}", "A"), ("{b}", "B")):
        text = text.replace(k, v)
    return text, m


def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    out = {}
    for name, fn in (("ELEKTRYKA.md", electrical_md), ("PALIWO.md", fuel_md), ("OLEJ.md", oil_md),
                     ("HYDRAULIKA.md", hydraulics_md), ("TLEN.md", oxygen_md), ("OGIEN.md", fire_md),
                     ("MECHANIK.md", engineer_md)):
        text, mer = fn()
        out[name] = mer
        with open(os.path.join(OUT_DIR, name), "w") as f:
            f.write(text)
        print("zapisano docs/systems/" + name)
    return out


if __name__ == "__main__":
    main()
