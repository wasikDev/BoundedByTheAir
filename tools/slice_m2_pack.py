#!/usr/bin/env python3
"""Dźwięki AN/M2 .50 (2026-12-01): nagranie z freesound + paczka GPT.

Gra odtwarza dźwięk co pocisk (GunFx.shot), więc serie tniemy na pojedyncze
strzały (od początku jednego do początku następnego) i osobno ostatni strzał
serii z pełnym wybrzmieniem ("ogon", grany po puszczeniu spustu).

Źródła (użytkownik: "jak najwięcej z autentycznego nagrania"):
  - nagranie: freesound.org/s/183656 (qubodup, "50 Caliber MG", CC0, wycięte
    z filmu agencji rządu USA): M2HB na pojeździe. Z niego wszystkie strzały:
    m2_ext_near (na zewnątrz blisko), m2_cab_near (przy własnej broni
    w kadłubie; pogłos i blachy dokłada magistrala Cabin), m2_cab_far
    (inne stanowisko: filtr "przez kadłub", dudnienie blach) i m2_ext_far
    (~200 m: pochłanianie powietrza, rozmyty atak).
  - paczka GPT B17F_ANM2_sound_effects.zip (synteza) tylko tam, czego
    nagranie nie ma: casings.wav -> brass_m2 (łuski na podłodze),
    charging_handle.wav -> m2_charge_N (przeładowanie przy zajęciu broni).

Poziomy: każda rola dostaje średnią głośność (RMS) poprzedniego zestawu
gpt_r83, żeby miks w grze się nie zmienił (szczyt najwyżej -1 dBFS).
Wynik: assets/audio/m2/*.ogg, potem python3 tools/gen_audio.py manifest.

    python3 tools/slice_m2_pack.py <plik .flac> <katalog rozpakowanej paczki>
"""
import json
import os
import subprocess
import sys
import tempfile

import numpy as np
import scipy.io.wavfile as wavfile
import scipy.signal as signal

from slice_bursts import full_scale, mono, onsets, write_ogg

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "assets", "audio", "m2")
SR = 48000
SHOTS = 12
# Nagranie ma trzy części (analiza serii 2026-12-01): 0-24 s ciężkie serie
# M2HB (środek widma 1,3-2,6 kHz, dużo basu, ~450-600/min), 25-31 s ostrzejsza
# lżejsza broń (4-4,6 kHz, prawie bez basu), 31,5-35 s mocno stłumione
# (0,3-0,6 kHz). Bierzemy tylko pierwszą część.
SOURCE_S = (0.0, 24.0)
# rola -> docelowe RMS [dBFS] pojedynczych strzałów (zestaw gpt_r83)
LEVEL = {"m2_cab_near": -18.0, "m2_cab_far": -22.0, "m2_ext_near": -24.6, "m2_ext_far": -21.1,
         "brass_m2": -33.2, "m2_charge": -30.0}
PEAK = 10 ** (-1.0 / 20.0)


def read(path: str) -> np.ndarray:
    if path.endswith(".wav"):
        sr, raw = wavfile.read(path)
        if raw.dtype == np.int32 or sr != SR:
            pass
        x = mono(raw)
        if sr == SR:
            return x
    with tempfile.TemporaryDirectory() as d:
        tmp = os.path.join(d, "x.wav")
        subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", path, "-ac", "1", "-ar", str(SR),
                        "-c:a", "pcm_f32le", tmp], check=True)
        _sr, raw = wavfile.read(tmp)
    return raw.astype(np.float64)


def fade(seg: np.ndarray, out_s: float, in_s: float = 0.001) -> np.ndarray:
    seg = seg.copy()
    n_in, n_out = int(in_s * SR), min(len(seg), int(out_s * SR))
    seg[:n_in] *= np.linspace(0.0, 1.0, n_in)
    seg[-n_out:] *= np.linspace(1.0, 0.0, n_out) ** 2
    return seg


def level(clips: list, role: str) -> list:
    """Wspólny mnożnik dla roli: średnie RMS = LEVEL, szczyt <= -1 dBFS."""
    cat = np.concatenate(clips)
    g = 10 ** (LEVEL[role] / 20.0) / max(np.sqrt(np.mean(cat ** 2)), 1e-9)
    g = min(g, PEAK / max(max(np.abs(c).max() for c in clips), 1e-9))
    return [c * g for c in clips]


def recording_bursts(x: np.ndarray, src: np.ndarray) -> tuple:
    """Nagranie: serie = onsety odległe o < 0,2 s; pojedyncze strzały pomijamy.
    Onsety z oryginału `x`, próbki z `src` (oryginał albo po filtrze)."""
    on = onsets(x, SR, 0.06)
    bursts, cur = [], [on[0]]
    for a in on[1:]:
        if (a - cur[-1]) / SR < 0.2:
            cur.append(a)
        else:
            bursts.append(cur)
            cur = [a]
    bursts.append(cur)
    bursts = [b for b in bursts if len(b) >= 4]
    pre = int(0.002 * SR)
    shots, tails = [], []
    for bi, b in enumerate(bursts):
        for a, c in zip(b[:-1], b[1:]):
            seg = src[a - pre: c - pre]
            # Fałszywe onsety (odbicie, połowa strzału): za krótkie albo
            # szczyt daleko od początku.
            if 0.075 <= len(seg) / SR <= 0.16 and np.argmax(np.abs(x[a - pre: c - pre])) < 0.02 * SR:
                shots.append(fade(seg, 0.008))
        nxt = next((o for o in on if o > b[-1] + int(0.2 * SR)), len(x))
        end = min(nxt - pre, b[-1] + int(1.2 * SR))
        tails.append(fade(src[b[-1] - pre: end], 0.25))
    return shots, tails, len(bursts)


def clusters(x: np.ndarray, gap_s: float, min_len_s: float) -> list:
    """Grona dźwięków rozdzielone ciszą (łuski, dwa przeładowania)."""
    hop = int(0.005 * SR)
    n = len(x) // hop
    e = np.sqrt(np.mean(x[: n * hop].reshape(n, hop) ** 2, axis=1))
    loud = e > e.max() * 0.03
    out, start, quiet = [], None, 0
    for i, l in enumerate(loud):
        if l:
            if start is None:
                start = i
            quiet = 0
        elif start is not None:
            quiet += 1
            if quiet * hop / SR >= gap_s:
                out.append((start, i - quiet + 1))
                start = None
    if start is not None:
        out.append((start, n))
    res = []
    for a, b in out:
        seg = x[max(0, a * hop - int(0.003 * SR)): min(len(x), b * hop + int(0.05 * SR))]
        if len(seg) / SR >= min_len_s:
            res.append(fade(seg, 0.04))
    return res


def by_peaks(x: np.ndarray, min_gap_s: float) -> list:
    """Łuski: kawałki od jednego mocnego uderzenia do następnego."""
    hop = int(0.02 * SR)
    n = len(x) // hop
    e = np.sqrt(np.mean(x[: n * hop].reshape(n, hop) ** 2, axis=1))
    peaks = []
    for i in range(n):
        if e[i] > 0.5 * e.max() and (not peaks or (i - peaks[-1]) * 0.02 >= min_gap_s):
            peaks.append(i)
    bounds = [max(0, p * hop - int(0.01 * SR)) for p in peaks] + [len(x)]
    return [fade(x[a:b], 0.06) for a, b in zip(bounds[:-1], bounds[1:])]


def through_hull(x: np.ndarray) -> np.ndarray:
    """Strzał z innego stanowiska słyszany przez kadłub: bez góry, dudnienie
    blach (rezonanse ~140 i ~320 Hz), krótkie odbicia wnętrza."""
    y = signal.sosfilt(signal.butter(4, 1100, "low", fs=SR, output="sos"), x)
    for f0, q, g in ((140.0, 4.0, 0.9), (320.0, 6.0, 0.5)):
        b, a = signal.iirpeak(f0, q, fs=SR)
        y = y + g * signal.lfilter(b, a, y)
    rng = np.random.default_rng(1944)
    n = int(0.06 * SR)
    ir = np.zeros(n)
    ir[0] = 1.0
    ir += rng.standard_normal(n) * np.exp(-np.arange(n) / (0.012 * SR)) * 0.05
    return signal.fftconvolve(y, ir)[: len(y)]


def distant(x: np.ndarray) -> np.ndarray:
    """~200 m: powietrze zjada górę, ziemia/wiatr rozmywają atak."""
    y = signal.sosfilt(signal.butter(3, 1700, "low", fs=SR, output="sos"), x)
    y = signal.sosfilt(signal.butter(2, 90, "high", fs=SR, output="sos"), y)
    rng = np.random.default_rng(200)
    n = int(0.09 * SR)
    ir = rng.standard_normal(n) * np.exp(-np.arange(n) / (0.025 * SR))
    ir[0] += 8.0
    return signal.fftconvolve(y, ir / np.abs(ir).sum())[: len(y)]


def pick(clips: list, n: int) -> list:
    idx = np.linspace(0, len(clips) - 1, min(n, len(clips))).round().astype(int)
    return [clips[i] for i in idx]


def main(flac: str, pack: str) -> None:
    os.makedirs(OUT, exist_ok=True)
    for f in os.listdir(OUT):
        if f.endswith(".ogg"):
            os.remove(os.path.join(OUT, f))
    report = {}
    rec = read(flac)[int(SOURCE_S[0] * SR): int(SOURCE_S[1] * SR)]
    sets = {}
    for role, proc in (("m2_cab_near", None), ("m2_ext_near", None),
                       ("m2_cab_far", through_hull), ("m2_ext_far", distant)):
        # Filtr na całym nagraniu (bez trzasków na brzegach cięć), cięcie wg
        # onsetów oryginału.
        shots, tails, nb = recording_bursts(rec, proc(rec) if proc else rec)
        sets[role] = (pick(shots, SHOTS), pick(tails, 3))
    report["nagranie"] = {"serie": nb, "strzaly": len(shots)}
    for role, (s, t) in sets.items():
        s = level(s, role)
        g = np.sqrt(np.mean(np.concatenate(s) ** 2)) / max(np.sqrt(np.mean(np.concatenate(sets[role][0]) ** 2)), 1e-9)
        t = [c * g for c in t]
        if max(np.abs(c).max() for c in t) > PEAK:
            t = [c * PEAK / max(np.abs(c).max() for c in t) for c in t]
        for k, c in enumerate(s):
            write_ogg(c, SR, os.path.join(OUT, "%s_%d.ogg" % (role, k)))
        for k, c in enumerate(t):
            write_ogg(c, SR, os.path.join(OUT, "%s_tail_%d.ogg" % (role, k)))
        report[role] = {"strzaly": len(s), "ogony": len(t)}
    for src, role in (("casings.wav", "brass_m2"), ("charging_handle.wav", "m2_charge")):
        x = read(os.path.join(pack, src))
        c = level(by_peaks(x, 0.3) if role == "brass_m2" else clusters(x, 0.25, 0.4), role)
        for k, y in enumerate(c):
            write_ogg(y, SR, os.path.join(OUT, "%s_%d.ogg" % (role, k)))
        report[role] = {"pliki": len(c), "dlugosci": [round(len(y) / SR, 2) for y in c]}
    print(json.dumps(report, indent=1))


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
