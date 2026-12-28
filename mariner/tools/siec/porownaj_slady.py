#!/usr/bin/env python3
"""Porównuje ślady stanu (flaga gry --slad=plik.jsonl) hosta i klientów w tych samych sekundach symulacji.
Użycie: porownaj_slady.py KATALOG   (pliki *.jsonl, host = ten z "host": true). Wypisuje pola, które się nie zgadzają."""
import collections, glob, json, os, re, sys

kat = sys.argv[1]
slady = {}
for p in sorted(glob.glob(os.path.join(kat, "*.jsonl"))):
    w = [json.loads(l) for l in open(p, encoding="utf-8")]
    if w:
        slady[os.path.basename(p)[:-6]] = w
host = next(n for n, w in slady.items() if w[0]["host"])
H = {round(w["t"]): w for w in slady[host]}
gra = os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../game/src/Gra/Gra.cs")
nazwy = {}
for m in re.finditer(r"\b([A-Z][A-Za-z0-9]*) = (\d+)\b", open(gra, encoding="utf-8").read().split("class Tel")[1]):
    nazwy.setdefault(int(m[2]), m[1])

for n, w in slady.items():
    if n == host:
        continue
    wsp = [x for x in w if round(x["t"]) in H]
    print(f"\n== {n}: {len(wsp)} wspólnych sekund, status: {w[-1]['status']}")
    rozne = collections.Counter(); przyklad = {}
    tel = collections.defaultdict(list); kab = collections.Counter(); kab_poprz = set()
    for x in wsp:
        h = H[round(x["t"])]
        for k in ("gracze", "boty", "dziury", "szyby", "pogoda", "morze", "fala", "raport", "km", "czesci", "kmz"):
            if k == "km":   # ostatni stan km i spust; kąty i liczba naboi w serii różnią się o opóźnienie
                a = {b: v[1] for b, v in h[k].items()}; c = {b: v[1] for b, v in x[k].items()}
            elif k == "pogoda":   # wiatr zaokrąglony do 0,1 kt po obu stronach różni się o 0,1 przy tej samej wartości
                a, c = h[k][:2], x[k][:2]
                if a == c and max(abs(p - q) for p, q in zip(h[k][2:], x[k][2:])) > 0.25: a = h[k]
            else:
                a, c = h[k], x[k]
            if k in ("gracze", "boty") and (round(x["t"]) < 9 or round(x["t"]) > wsp[-1]["t"] - 3):
                continue   # dołączanie na początku i wychodzenie na końcu próby, nie błąd
            if a != c:
                rozne[k] += 1; przyklad[k] = (round(x["t"]), a, c)
        rozne_teraz = set()
        for i, (a, c) in enumerate(zip(h["kabina"], x["kabina"])):
            if abs(a - c) > 2e-3:
                rozne_teraz.add(i)
                if i in kab_poprz:   # zmiana w chwili próbkowania widać raz; liczy się różnica dwie sekundy z rzędu
                    kab[i] += 1
        kab_poprz = rozne_teraz
        for i, (a, c) in enumerate(zip(h["tel"], x["tel"])):
            tel[i].append(abs(a - c))
    for k, v in rozne.most_common():
        print(f"  {k}: różne w {v} s, np. t={przyklad[k][0]} host={przyklad[k][1]} klient={przyklad[k][2]}")
    print("  kabina, elementy różne co najmniej 3 s z rzędu (indeks: liczba sekund):", {i: v for i, v in kab.items() if v > 1} or "brak")
    ost, ho = wsp[-1], H[round(wsp[-1]["t"])] if wsp else None
    zle = [(nazwy.get(i, i), round(ho["tel"][i], 4), round(ost["tel"][i], 4)) for i in range(len(ost["tel"]))
           if abs(ho["tel"][i] - ost["tel"][i]) > max(0.02 * abs(ho["tel"][i]), 0.02)]
    print("  telemetria w ostatniej sekundzie, różnice > 2 %:", zle or "brak")
    if ost["trafLok"]:
        print(f"  trafienia w Zero z własnego km: {ost['trafLok']}")
w = slady[host][-1]
print(f"\n== {host} (host): trafienia przyjęte od strzelców-klientów {w['trafZdal']}, te same serie liczone u hosta dałyby {w['trafZdalHost']}")

# włazy i szybki (flaga --wlazy): kolejne stany każdego elementu u hosta i u klientów
for e in w.get("wlazy", {}):
    prz = {}
    for n, s in slady.items():
        l = []
        for x in s:
            if not l or l[-1][1] != x["wlazy"][e]:
                l.append((round(x["t"]), x["wlazy"][e]))
        prz[n] = l
    ruchy = {n: [v for _, v in l] for n, l in prz.items()}
    if any(len(r) > 1 for r in ruchy.values()):
        ta_sama = all(r == ruchy[host] for r in ruchy.values())
        print(f"  {e}: host (sekunda, stan) {prz[host]};", "ta sama kolejność u wszystkich" if ta_sama else f"RÓŻNE: {prz}")
