#!/usr/bin/env python3
"""Tnie serie strzałów z paczki WAV (B17F_R83 .../Audio) na pojedyncze strzały.

Gra odtwarza dźwięk co pocisk (GunFx.shot), więc z każdej serii bierzemy
strzały od początku jednego do początku następnego (z krótkim wyciszeniem),
a ostatni strzał z pełnym wybrzmieniem jako "ogon" grany po puszczeniu spustu.
Łuski i przeloty kopiujemy bez cięcia. Wynik: assets/audio/gpt_r83/*.ogg
i wpisy w manifeście (python3 tools/gen_audio.py manifest).

    python3 tools/slice_bursts.py <katalog Audio z paczki>
"""
import glob
import json
import os
import subprocess
import sys

import numpy as np
import scipy.io.wavfile as wavfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "assets", "audio", "gpt_r83")
# prefiks pliku -> (id, min. odstęp strzałów [s])
BURSTS = {
    "B17_50_kabina_blisko": ("m2_cab_near", 0.06),
    "B17_50_kabina_daleko": ("m2_cab_far", 0.06),
    "B17_50_zew_blisko": ("m2_ext_near", 0.06),
    "B17_50_zew_daleko": ("m2_ext_far", 0.06),
    "Bf109_13mm_zew_blisko": ("mg131_near", 0.055),
    "Bf109_13mm_zew_daleko": ("mg131_far", 0.055),
    "Bf109_20mm_zew_blisko": ("mg151_near", 0.075),
    "Bf109_20mm_zew_daleko": ("mg151_far", 0.075),
}
COPY = {"Luska_metal": "brass_metal", "Przelot_Bf109": "flyby_bf109"}


def full_scale(raw: np.ndarray) -> float:
    if raw.dtype == np.int16:
        return 32768.0
    if raw.dtype == np.int32:
        return 2147483648.0
    return 1.0


def mono(raw: np.ndarray) -> np.ndarray:
    # Bez normalizacji: warianty odległości mają w paczce różne poziomy.
    x = raw.astype(np.float64) / full_scale(raw)
    if x.ndim > 1:
        x = x.mean(axis=1)
    return x


def onsets(x: np.ndarray, sr: int, min_gap: float) -> list:
    hop = int(sr * 0.001)
    n = len(x) // hop
    e = np.sqrt(np.mean(x[: n * hop].reshape(n, hop) ** 2, axis=1))
    le = np.log(e + 1e-4)
    d = np.diff(le, prepend=le[0])
    # Kandydaci: skok energii; z każdego okna min_gap zostaje najsilniejszy.
    cand = [i for i in range(2, n) if d[i] > 0.6 and e[i] > 0.05 * e.max()]
    out = []
    for i in cand:
        if out and (i - out[-1]) * 0.001 < min_gap:
            if d[i] > d[out[-1]]:
                out[-1] = i
            continue
        out.append(i)
    return [i * hop for i in out]


def write_ogg(y: np.ndarray, sr: int, path: str) -> None:
    tmp = path + ".tmp.wav"
    wavfile.write(tmp, sr, (np.clip(y, -1.0, 1.0) * 32767).astype(np.int16))
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", tmp, "-c:a", "libvorbis", "-q:a", "6", path], check=True)
    os.remove(tmp)


def main(src: str) -> None:
    os.makedirs(OUT, exist_ok=True)
    report = {}
    for prefix, (ident, gap) in BURSTS.items():
        shots, tails = [], []
        for f in sorted(glob.glob(os.path.join(src, prefix + "_*.wav"))):
            sr, raw = wavfile.read(f)
            x = mono(raw)
            on = onsets(x, sr, gap)
            pre = int(0.002 * sr)
            fade = int(0.008 * sr)
            for a, b in zip(on[:-1], on[1:]):
                seg = x[max(0, a - pre): b - pre].copy()
                seg[-fade:] *= np.linspace(1.0, 0.0, fade)
                shots.append((sr, seg))
            tail = x[max(0, on[-1] - pre):].copy()
            tail[-fade * 4:] *= np.linspace(1.0, 0.0, fade * 4)
            tails.append((sr, tail))
        # Najwyżej 12 strzałów na wariant: równomiernie z obu serii.
        pick = np.linspace(0, len(shots) - 1, min(12, len(shots))).round().astype(int)
        for k, i in enumerate(pick):
            write_ogg(shots[i][1], shots[i][0], os.path.join(OUT, "%s_%d.ogg" % (ident, k)))
        for k, (sr, t) in enumerate(tails):
            write_ogg(t, sr, os.path.join(OUT, "%s_tail_%d.ogg" % (ident, k)))
        report[ident] = {"shots": len(pick), "tails": len(tails)}
    for prefix, ident in COPY.items():
        for k, f in enumerate(sorted(glob.glob(os.path.join(src, prefix + "_*.wav")))):
            sr, raw = wavfile.read(f)
            y = raw.astype(np.float64) / full_scale(raw)
            if ident.startswith("brass"):
                y = y.mean(axis=1) if y.ndim > 1 else y
            write_ogg(y, sr, os.path.join(OUT, "%s_%d.ogg" % (ident, k)))
        report[ident] = {"files": k + 1}
    print(json.dumps(report, indent=1))


if __name__ == "__main__":
    main(sys.argv[1])
