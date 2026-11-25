#!/usr/bin/env python3
"""Generator dźwięków B-17F: synteza fizyczna (bez nagrań z zewnątrz).

Wszystkie dźwięki powstają tutaj z modeli źródeł (impulsy spalin
9-cylindrowego silnika gwiazdowego, tony przejścia łopat śmigła, fala
podmuchu wylotu lufy, mody drgań blach, szum turbulencji), więc są
własnym utworem projektu (CC0, docs/AUDIO.md). Wynik jest deterministyczny
(stałe ziarno), pętle są cykliczne (bez trzasku na sklejeniu).

Użycie:
    python3 tools/gen_audio.py              # wszystko -> assets/audio/
    python3 tools/gen_audio.py engine gun   # tylko wybrane grupy
    python3 tools/gen_audio.py --wav DIR    # dodatkowo WAV do odsłuchu

Wymaga: numpy, scipy, ffmpeg (libvorbis).
Wyjście: assets/audio/<grupa>/<id>.ogg i nodes/audio/audio_manifest.gd
(identyfikatory, pętle, obroty odniesienia warstw silnika).
"""
from __future__ import annotations

import os
import subprocess
import sys
import tempfile

import numpy as np
from scipy import signal

SR = 44100
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "assets", "audio")
MANIFEST = os.path.join(ROOT, "nodes", "audio", "audio_manifest.gd")
OGG_QUALITY = "6"

# --------------------------------------------------------------- narzędzia


def rng_for(name: str) -> np.random.Generator:
    """Osobne, stałe ziarno dla każdego dźwięku (zmiana jednego nie rusza innych)."""
    h = 2166136261
    for ch in name.encode():
        h = ((h ^ ch) * 16777619) & 0xFFFFFFFF
    return np.random.default_rng(h)


def t_axis(n: int) -> np.ndarray:
    return np.arange(n) / SR


def periodic_noise(n: int, rng: np.random.Generator, shape=None) -> np.ndarray:
    """Szum o widmie |H(f)|, cykliczny (długość n), RMS = 1."""
    spec = np.fft.rfft(rng.standard_normal(n))
    if shape is not None:
        f = np.fft.rfftfreq(n, 1.0 / SR)
        spec *= shape(np.maximum(f, 1e-3))
    x = np.fft.irfft(spec, n)
    return x / (np.sqrt(np.mean(x * x)) + 1e-12)


def pink(f):
    return 1.0 / np.sqrt(f)


def band(lo: float, hi: float, order: int = 2):
    """Kształt widma: pasmo lo..hi (łagodne zbocza Butterwortha)."""
    def h(f):
        a = 1.0 / np.sqrt(1.0 + (lo / f) ** (2 * order)) if lo > 0 else 1.0
        b = 1.0 / np.sqrt(1.0 + (f / hi) ** (2 * order)) if hi > 0 else 1.0
        return a * b
    return h


def sos_bp(lo: float, hi: float, order: int = 2):
    return signal.butter(order, [lo, hi], btype="bandpass", fs=SR, output="sos")


def sos_lp(fc: float, order: int = 2):
    return signal.butter(order, fc, btype="lowpass", fs=SR, output="sos")


def sos_hp(fc: float, order: int = 2):
    return signal.butter(order, fc, btype="highpass", fs=SR, output="sos")


def filt(x: np.ndarray, sos) -> np.ndarray:
    return signal.sosfilt(sos, x)


def filt_loop(x: np.ndarray, sos) -> np.ndarray:
    """Filtr bez szwu dla pętli: filtruje 3 kopie i bierze środkową."""
    n = len(x)
    y = signal.sosfilt(sos, np.concatenate([x, x, x]))
    return y[n:2 * n]


def circ_conv(x: np.ndarray, k: np.ndarray) -> np.ndarray:
    n = len(x)
    kk = np.zeros(n)
    m = min(len(k), n)
    kk[:m] = k[:m]
    return np.fft.irfft(np.fft.rfft(x) * np.fft.rfft(kk), n)


def lin_conv(x: np.ndarray, k: np.ndarray) -> np.ndarray:
    return signal.fftconvolve(x, k)[: len(x)]


def put_impulse(buf: np.ndarray, t_s: float, amp: float, wrap: bool = True) -> None:
    """Impuls w czasie ułamkowym (interpolacja liniowa)."""
    p = t_s * SR
    i = int(np.floor(p))
    fr = p - i
    n = len(buf)
    for j, a in ((i, 1.0 - fr), (i + 1, fr)):
        if wrap:
            buf[j % n] += amp * a
        elif 0 <= j < n:
            buf[j] += amp * a


def env_exp(n: int, tau_s: float, attack_s: float = 0.0) -> np.ndarray:
    t = t_axis(n)
    e = np.exp(-t / max(tau_s, 1e-5))
    if attack_s > 0:
        e *= 1.0 - np.exp(-t / attack_s)
    return e


def modal(n: int, rng: np.random.Generator, modes) -> np.ndarray:
    """Suma tłumionych sinusów: [(f, tau, amp), ...] (drgania blachy, części)."""
    t = t_axis(n)
    y = np.zeros(n)
    for f, tau, a in modes:
        y += a * np.sin(2 * np.pi * f * t + rng.uniform(0, 2 * np.pi)) * np.exp(-t / tau)
    return y


def plate_modes(rng: np.random.Generator, f0: float, count: int, tau: float, spread: float = 1.0):
    """Nieharmoniczne mody cienkiej płyty (gęstość rośnie z częstotliwością)."""
    out = []
    for k in range(count):
        f = f0 * (1.0 + spread * (k * 0.87 + rng.uniform(0, 0.9)) ** 1.35)
        out.append((f, tau * rng.uniform(0.5, 1.2) / (1.0 + 0.15 * k), rng.uniform(0.3, 1.0) / (1.0 + 0.25 * k)))
    return out


def softclip(x: np.ndarray, drive: float) -> np.ndarray:
    return np.tanh(drive * x) / np.tanh(drive)


def fade(x: np.ndarray, fin_s: float = 0.002, fout_s: float = 0.02) -> np.ndarray:
    n = len(x)
    a = min(int(fin_s * SR), n // 2)
    b = min(int(fout_s * SR), n // 2)
    y = x.copy()
    if a > 0:
        y[:a] *= np.linspace(0, 1, a) ** 2
    if b > 0:
        y[-b:] *= np.linspace(1, 0, b) ** 2
    return y


def norm_peak(x: np.ndarray, peak: float = 0.89) -> np.ndarray:
    return x * (peak / (np.max(np.abs(x)) + 1e-12))


def norm_rms(x: np.ndarray, rms_db: float) -> np.ndarray:
    """Pętla o zadanej głośności RMS [dBFS], szczyty miękko ograniczone."""
    r = np.sqrt(np.mean(x * x)) + 1e-12
    y = x * (10 ** (rms_db / 20.0) / r)
    pk = np.max(np.abs(y))
    if pk > 0.95:
        y = 0.95 * np.tanh(y / 0.95)
    return y


def trim_tail(x: np.ndarray, db: float = -70.0) -> np.ndarray:
    thr = np.max(np.abs(x)) * 10 ** (db / 20.0)
    idx = np.nonzero(np.abs(x) > thr)[0]
    end = min(len(x), (idx[-1] + int(0.01 * SR)) if len(idx) else len(x))
    return fade(x[:end], 0.0005, min(0.05, 0.3 * end / SR))


def decorrelated_reverb(x: np.ndarray, rng: np.random.Generator, t60: float, wet: float,
                        lo: float = 150.0, hi: float = 6000.0, predelay_s: float = 0.004) -> np.ndarray:
    """Pogłos z szumu o zanikającej obwiedni (krótki, metaliczny kadłub)."""
    n = int(t60 * SR)
    ir = rng.standard_normal(n) * np.exp(-6.9 * t_axis(n) / t60)
    ir = filt(ir, sos_bp(lo, hi))
    ir[: int(predelay_s * SR)] = 0.0
    ir /= np.sqrt(np.sum(ir * ir)) + 1e-12
    y = np.concatenate([x, np.zeros(n)])
    rev = signal.fftconvolve(y, ir)[: len(y)]
    return y + wet * rev * (np.sqrt(np.sum(x * x)) / (np.sqrt(np.sum(rev * rev)) + 1e-12))


# ---------------------------------------------------------------- zapis

_written: dict[str, dict] = {}
_wav_dir: str | None = None


def save(group: str, name: str, x: np.ndarray, loop: bool = False, meta: dict | None = None) -> None:
    os.makedirs(os.path.join(OUT, group), exist_ok=True)
    path = os.path.join(OUT, group, name + ".ogg")
    x = np.clip(x, -1.0, 1.0)
    pcm = (x * 32767.0).astype("<i2")
    with tempfile.NamedTemporaryFile(suffix=".raw", delete=False) as f:
        f.write(pcm.tobytes())
        raw = f.name
    try:
        subprocess.run(["ffmpeg", "-loglevel", "error", "-y", "-f", "s16le", "-ar", str(SR), "-ac", "1", "-i", raw,
                        "-c:a", "libvorbis", "-q:a", OGG_QUALITY, "-map_metadata", "-1", "-fflags", "+bitexact",
                        "-flags:a", "+bitexact", path], check=True)
        if _wav_dir:
            os.makedirs(os.path.join(_wav_dir, group), exist_ok=True)
            subprocess.run(["ffmpeg", "-loglevel", "error", "-y", "-f", "s16le", "-ar", str(SR), "-ac", "1", "-i", raw,
                            os.path.join(_wav_dir, group, name + ".wav")], check=True)
    finally:
        os.unlink(raw)
    rel = "res://assets/audio/%s/%s.ogg" % (group, name)
    entry = {"path": rel, "loop": loop, "length": round(len(x) / SR, 4)}
    if meta:
        entry.update(meta)
    _written[name] = entry
    print("  %-28s %6.2f s %s" % (group + "/" + name, len(x) / SR, "pętla" if loop else ""))


# ================================================================ SILNIK
#
# Wright R-1820-97 Cyclone: 9 cylindrów w gwieździe, czterosuw (zapłon co
# 80° wału, 4,5 zapłonu na obrót), kolejność zapłonu 1-3-5-7-9-2-4-6-8.
# Przekładnia śmigła 0,5625 (16:9), śmigło Hamilton Standard 3-łopatowe:
# ton przejścia łopat = 3 * 0,5625 = 1,6875 * obroty wału.
# Pętla warstwy ma całkowitą liczbę cykli (2 obroty) i całkowitą liczbę
# przejść łopat: 8 cykli = 27 przejść, więc długość to wielokrotność 8 cykli.

FIRING_ORDER = [1, 3, 5, 7, 9, 2, 4, 6, 8]
GEAR = 0.5625
BLADES = 3
ENGINE_RPMS = [600, 1000, 1400, 1800, 2200, 2500]


def _engine_loop_len(rpm: float, target_s: float) -> tuple[int, float, int]:
    cycle_s = 120.0 / rpm
    unit = 8 * cycle_s
    k = max(1, int(round(target_s / unit)))
    n = int(round(k * unit * SR))
    rpm_eff = 120.0 * (8 * k) * SR / n
    return n, rpm_eff, 8 * k


def _exhaust_kernel(rng: np.random.Generator, load: float, bark: float) -> np.ndarray:
    """Pojedynczy impuls spalin z kolektora: ostre narastanie (wydmuch),
    rezonanse rur (kolektor pierścieniowy, króciec), turbulentny szum."""
    n = int(0.045 * SR)
    t = t_axis(n)
    tau = 0.0012 + 0.0009 * (1 - load)
    blow = (t / tau) * np.exp(1.0 - t / tau)
    blow -= 0.55 * (t / (3 * tau)) * np.exp(1.0 - t / (3 * tau))  # podciśnienie po fali
    res = modal(n, rng, [(rng.uniform(95, 135), 0.010, 0.55), (rng.uniform(210, 260), 0.006, 0.45),
                         (rng.uniform(520, 680), 0.0035, 0.35 * bark), (rng.uniform(1300, 1700), 0.0018, 0.25 * bark)])
    nz = filt(rng.standard_normal(n), sos_bp(250, 7000)) * np.exp(-t / (0.0035 + 0.002 * load))
    k = blow + 0.55 * res + (0.35 + 0.35 * bark) * nz * 0.35
    return k * (1 - np.exp(-t / 0.0002))


def engine_layer(rpm: float, load: float, name: str, target_s: float = 4.2) -> None:
    rng = rng_for(name)
    n, rpm_eff, cycles = _engine_loop_len(rpm, target_s)
    f_rev = rpm_eff / 60.0
    cycle_s = 2.0 / f_rev
    fire_dt = cycle_s / 9.0
    lo = 1.0 - load
    # Rozrzut cylindrów (stały) i spalania (z cyklu na cykl, większy na małym gazie).
    cyl_amp = 1.0 + rng.normal(0, 0.09, 10)
    cyl_dt = rng.normal(0, 0.035 * fire_dt, 10)
    variants = 6
    trains = [np.zeros(n) for _ in range(variants)]
    pops = np.zeros(n)
    for c in range(cycles):
        for j, cyl in enumerate(FIRING_ORDER):
            t0 = (c * 9 + j) * fire_dt + cyl_dt[cyl]
            jit = rng.normal(0, (0.012 + 0.05 * lo) * fire_dt)
            a = cyl_amp[cyl] * max(0.05, 1.0 + rng.normal(0, 0.05 + 0.22 * lo))
            if lo > 0.5 and rng.random() < 0.03 * lo:
                a *= rng.uniform(0.0, 0.35)  # niepełne spalanie na małym gazie
                if rng.random() < 0.5:
                    pops[int(((t0 + rng.uniform(0.2, 0.8) * fire_dt) * SR)) % n] += rng.uniform(0.4, 1.0)
            put_impulse(trains[rng.integers(variants)], t0 + jit, a)
    bark = 0.55 + 0.45 * load
    exhaust = np.zeros(n)
    for v in range(variants):
        exhaust += circ_conv(trains[v], _exhaust_kernel(rng, load, bark))
    exhaust /= np.sqrt(np.mean(exhaust ** 2)) + 1e-12
    # Strzały w kolektorze (afterfire) na małym gazie: suche trzaski.
    if np.any(pops):
        pk = filt(rng.standard_normal(int(0.012 * SR)), sos_bp(600, 9000)) * env_exp(int(0.012 * SR), 0.0025)
        pk += modal(len(pk), rng, [(180, 0.008, 1.5)])
        exhaust += 0.9 * circ_conv(pops, pk) / (np.sqrt(np.mean(pk ** 2)) * 30 + 1e-9)
    t = t_axis(n)
    # Śmigło: harmoniczne przejścia łopat (rosną z prędkością końca łopaty,
    # Mach końca ~0,8 przy 2500 obr/min), szum modulowany przejściem łopat.
    f_bpf = BLADES * GEAR * f_rev
    tip = (rpm_eff / 2500.0)
    prop = np.zeros(n)
    for m in range(1, 16):
        amp = (1.0 / m ** (1.7 - 0.8 * tip)) * (0.6 + 0.6 * load)
        prop += amp * np.sin(2 * np.pi * m * f_bpf * t + rng.uniform(0, 2 * np.pi))
    prop /= np.sqrt(np.mean(prop ** 2)) + 1e-12
    swish = periodic_noise(n, rng, band(150, 2500, 1)) * (1.0 + 0.8 * np.cos(2 * np.pi * f_bpf * t)) ** 2
    swish /= np.sqrt(np.mean(swish ** 2))
    # Mechanika: popychacze zaworów (18 zdarzeń na cykl), przekładnia
    # śmigła (zazębienie ~28x obroty), wirnik sprężarki wewnętrznej (7,14:1).
    clicks = np.zeros(n)
    for c in range(cycles):
        for k in range(18):
            put_impulse(clicks, (c * 18 + k) * cycle_s / 18 + rng.normal(0, 0.0002), rng.uniform(0.5, 1.0))
    ck = filt(rng.standard_normal(int(0.004 * SR)), sos_bp(2500, 9000)) * env_exp(int(0.004 * SR), 0.0007)
    mech = circ_conv(clicks, ck)
    mech /= np.sqrt(np.mean(mech ** 2)) + 1e-12
    gear_whine = np.sin(2 * np.pi * 28 * f_rev * t) * (1 + 0.3 * np.sin(2 * np.pi * f_rev * t))
    blower = np.sin(2 * np.pi * 128 * f_rev * t) + 0.4 * np.sin(2 * np.pi * 256 * f_rev * t)
    body = periodic_noise(n, rng, lambda f: band(25, 400, 2)(f) * pink(f))
    mix = (1.0 * exhaust * (0.55 + 0.45 * load)
           + (0.30 + 0.25 * tip) * prop
           + (0.20 + 0.15 * tip) * swish
           + (0.06 + 0.06 * lo) * mech
           + 0.025 * gear_whine + 0.012 * blower * tip
           + 0.25 * body)
    # Gęsty dół (gondola, skrzydło), lekka saturacja jak w realnym nagraniu z bliska.
    mix = filt_loop(mix, sos_hp(22, 2))
    low = filt_loop(mix, sos_lp(180, 2))
    mix = mix + (0.5 + 0.5 * load) * low
    mix = softclip(mix / (np.max(np.abs(mix)) + 1e-9) * 1.0, 1.6 + 1.2 * load)
    mix = filt_loop(mix, sos_lp(11000, 2))
    save("engine", name, norm_rms(mix, -14.0), loop=True, meta={"rpm": round(rpm_eff, 3), "load": load})


def engine_crank(name: str = "engine_crank", rpm: float = 160.0) -> None:
    """Obracanie wału rozrusznikiem: sprężanie w cylindrach (bez zapłonu),
    stukot zaworów, wycie przekładni rozrusznika, śmigło świszczy powoli."""
    rng = rng_for(name)
    n, rpm_eff, cycles = _engine_loop_len(rpm, 6.0)
    f_rev = rpm_eff / 60.0
    cycle_s = 2.0 / f_rev
    t = t_axis(n)
    comp = np.zeros(n)
    for c in range(cycles):
        for j in range(9):
            put_impulse(comp, (c * 9 + j) * cycle_s / 9 + rng.normal(0, 0.002), rng.uniform(0.8, 1.1))
    kn = int(0.09 * SR)
    kern = filt(rng.standard_normal(kn), sos_bp(120, 1800)) * env_exp(kn, 0.025, 0.006)
    kern += 0.8 * modal(kn, rng, [(70, 0.03, 1.0), (140, 0.02, 0.4)])
    chuff = circ_conv(comp, kern)
    # Ruch obrotowy: nierówny (szarpnięcia przy sprężaniu).
    torque = 1.0 + 0.35 * np.cos(2 * np.pi * 4.5 * f_rev * t)
    starter = sum(np.sin(2 * np.pi * h * 36 * f_rev * t * 6 + rng.uniform(0, 6)) / h for h in (1, 2, 3))
    clicks = np.zeros(n)
    for c in range(cycles):
        for k in range(18):
            put_impulse(clicks, (c * 18 + k) * cycle_s / 18, rng.uniform(0.4, 1.0))
    ck = filt(rng.standard_normal(int(0.006 * SR)), sos_bp(1500, 7000)) * env_exp(int(0.006 * SR), 0.0012)
    mech = circ_conv(clicks, ck)
    f_bpf = BLADES * GEAR * f_rev
    swish = periodic_noise(n, rng, band(200, 1500, 1)) * (0.3 + np.cos(np.pi * f_bpf * t) ** 8)
    mix = (chuff / (np.std(chuff) + 1e-9) * torque + 0.25 * starter * torque + 0.35 * mech / (np.std(mech) + 1e-9)
           + 0.25 * swish / (np.std(swish) + 1e-9))
    save("engine", name, norm_rms(filt_loop(mix, sos_hp(30)), -18.0), loop=True, meta={"rpm": round(rpm_eff, 3)})


def engine_windmill(name: str = "engine_windmill", rpm: float = 1000.0) -> None:
    """Silnik bez zapłonu kręcony przez śmigło (wiatrakowanie)."""
    rng = rng_for(name)
    n, rpm_eff, cycles = _engine_loop_len(rpm, 4.0)
    f_rev = rpm_eff / 60.0
    t = t_axis(n)
    f_bpf = BLADES * GEAR * f_rev
    prop = sum(np.sin(2 * np.pi * m * f_bpf * t + rng.uniform(0, 6)) / m ** 1.8 for m in range(1, 10))
    swish = periodic_noise(n, rng, band(150, 3000, 1)) * (1.0 + 0.9 * np.cos(2 * np.pi * f_bpf * t)) ** 2
    comp = np.zeros(n)
    for c in range(cycles):
        for j in range(9):
            put_impulse(comp, (c * 9 + j) * (2.0 / f_rev) / 9, rng.uniform(0.7, 1.0))
    kn = int(0.02 * SR)
    chuff = circ_conv(comp, filt(rng.standard_normal(kn), sos_bp(100, 900)) * env_exp(kn, 0.006))
    mix = 0.6 * prop / np.std(prop) + 0.7 * swish / np.std(swish) + 0.5 * chuff / (np.std(chuff) + 1e-9)
    save("engine", name, norm_rms(filt_loop(mix, sos_hp(25)), -18.0), loop=True, meta={"rpm": round(rpm_eff, 3)})


def turbo_whine(name: str = "turbo_whine") -> None:
    """Turbosprężarka GE B-2 (do ~24 000 obr/min, odniesienie 20 000): ton
    łopatek turbiny i wirnika sprężarki, szum przepływu przez kierownicę."""
    rng = rng_for(name)
    n = int(round(3.0 * SR))
    t = t_axis(n)
    f_ref = 20000.0 / 60.0  # 333 Hz wał
    f0 = round(f_ref * 3.0) / 3.0  # całkowita liczba okresów w 3 s
    tones = np.zeros(n)
    for mult, a in ((9, 0.6), (18, 0.25), (12, 0.8), (24, 0.3), (36, 0.12)):
        f = mult * f0
        wob = 0.002 * np.sin(2 * np.pi * (1.0 / 3.0) * t * rng.integers(1, 4))
        tones += a * np.sin(2 * np.pi * f * t * (1 + wob) + rng.uniform(0, 6))
    rush = periodic_noise(n, rng, lambda f: band(1200, 9000, 2)(f) * (1 + 3 * np.exp(-((f - 4000) / 700) ** 2)))
    hum = periodic_noise(n, rng, band(200, 900, 2))
    mix = tones / np.std(tones) + 0.55 * rush + 0.25 * hum
    save("engine", name, norm_rms(mix, -20.0), loop=True, meta={"rpm": 20000.0})


def starter_whine(name: str = "starter_whine") -> None:
    """Rozrusznik inercyjny Eclipse: koło zamachowe rozpędzane silnikiem
    elektrycznym (odniesienie = pełne obroty); wycie przekładni i szczotek."""
    rng = rng_for(name)
    n = int(round(2.0 * SR))
    t = t_axis(n)
    f0 = 220.0
    tone = sum(a * np.sin(2 * np.pi * f0 * h * t + rng.uniform(0, 6)) for h, a in ((1, 1.0), (2, 0.5), (3, 0.6), (5, 0.3), (7, 0.25), (11, 0.12)))
    brush = periodic_noise(n, rng, band(2000, 9000, 2)) * (1 + 0.5 * np.sin(2 * np.pi * f0 * 2 * t))
    mix = tone / np.std(tone) + 0.35 * brush
    save("engine", name, norm_rms(mix, -20.0), loop=True)


def engine_oneshots() -> None:
    # Sprzęgnięcie rozrusznika: szczęk zapadek, uderzenie.
    rng = rng_for("starter_mesh")
    n = int(0.5 * SR)
    x = modal(n, rng, plate_modes(rng, 650, 10, 0.05)) * env_exp(n, 0.08, 0.0005)
    x += 1.5 * filt(rng.standard_normal(n), sos_bp(80, 600)) * env_exp(n, 0.03)
    save("engine", "starter_mesh", trim_tail(norm_peak(x, 0.7)))
    # Zapalenie silnika: kilka nierównych wybuchów, kaszel, potem ryk (2,5 s).
    for v in range(3):
        rng = rng_for("engine_catch_%d" % v)
        n = int(2.8 * SR)
        x = np.zeros(n)
        t_s = 0.05
        k = 0
        while t_s < 2.4:
            amp = rng.uniform(0.3, 1.0) * (0.4 if k < 3 else 1.0)
            pl = int(0.12 * SR)
            pulse = _exhaust_kernel(rng, 0.8, 1.0)
            pulse = np.concatenate([pulse, np.zeros(pl)])[:pl]
            pulse += 0.6 * filt(rng.standard_normal(pl), sos_bp(60, 3000)) * env_exp(pl, 0.03 if k < 4 else 0.015)
            i = int(t_s * SR)
            x[i:i + pl] += amp * pulse[: max(0, min(pl, n - i))]
            # Pierwsze zapłony rzadkie, potem silnik łapie (odstępy maleją).
            gap = rng.uniform(0.12, 0.32) if k < 4 else max(0.02, 0.09 - 0.008 * (k - 4))
            if k == 2:
                gap += rng.uniform(0.15, 0.4)  # przerwa (kaszel)
            t_s += gap
            k += 1
        smoke = filt(rng.standard_normal(n), sos_bp(40, 400)) * env_exp(n, 1.0, 0.6)
        x += 0.25 * smoke
        x = softclip(norm_peak(x, 1.0), 2.0)
        save("engine", "engine_catch_%d" % v, trim_tail(norm_peak(x, 0.85)))
    # Strzał w kolektorze / przerywanie zapłonu.
    for v in range(4):
        rng = rng_for("backfire_%d" % v)
        n = int(0.6 * SR)
        x = 1.5 * modal(n, rng, [(rng.uniform(90, 140), 0.04, 1.0), (rng.uniform(300, 400), 0.02, 0.5)])
        x += filt(rng.standard_normal(n), sos_bp(150, 8000)) * env_exp(n, 0.012 + 0.01 * v)
        x[: int(0.0008 * SR)] *= 2.0
        x = decorrelated_reverb(x, rng, 0.5, 0.2, 100, 3000)
        save("engine", "backfire_%d" % v, trim_tail(norm_peak(softclip(norm_peak(x, 1), 1.8), 0.85)))


def gen_engine() -> None:
    print("silnik R-1820")
    for rpm in ENGINE_RPMS:
        engine_layer(rpm, 1.0, "engine_%d_load" % rpm)
        engine_layer(rpm, 0.0, "engine_%d_coast" % rpm)
    engine_crank()
    engine_windmill()
    turbo_whine()
    starter_whine()
    engine_oneshots()


# ================================================================ BROŃ
#
# Browning AN/M2 .50: ~800 strz./min, prędkość wylotowa ~870 m/s (fala
# uderzeniowa pocisku + podmuch wylotu), zamek uderza w przód ~25 ms
# po strzale. Wariant "ext" = przy otwartym oknie (prawie wolne pole),
# "int" = w kadłubie (odbicia od blach, pogłos rury), "far" = z daleka.


def gun_shot(name: str, rng: np.random.Generator, cal: float, space: str) -> np.ndarray:
    n = int(0.9 * SR)
    t = t_axis(n)
    s = 1.0 / cal  # .30 krótszy i jaśniejszy
    # Podmuch wylotu: fala N (ostre narastanie, podciśnienie) ~1,2 ms.
    w = 0.0011 * cal
    nwave = np.where(t < w, 1.0 - 2.0 * t / w, 0.0)
    nwave[0] = 0.0
    nwave = lin_conv(nwave, np.hanning(9) / np.sum(np.hanning(9)))
    # Turbulencja gazów prochowych: szum z opadającym pasmem.
    nz = rng.standard_normal(n)
    hi = filt(nz, sos_bp(1200 * s, 11000)) * env_exp(n, 0.008 * cal)
    mid = filt(nz, sos_bp(250, 2400 * s)) * env_exp(n, 0.030 * cal)
    # Korpus podmuchu: niski, krótki (bez dzwonienia), plus mod kołyski.
    thump = filt(nz, sos_bp(45, 220 * s)) * env_exp(n, 0.018 * cal, 0.0004) * 2.5
    thump += modal(n, rng, [(rng.uniform(70, 95) * s, 0.016 * cal, 0.6), (rng.uniform(150, 190) * s, 0.012, 0.4)])
    # Mechanizm: zamek do tyłu i w przód (dwa szczęki), dźwięk lufy/chłodnicy.
    mech = np.zeros(n)
    for d, a in ((0.004, 0.5), (0.024 * cal, 1.0)):
        i = int((d + rng.normal(0, 0.0007)) * SR)
        m = int(0.05 * SR)
        clank = modal(m, rng, plate_modes(rng, 1100 * s, 8, 0.012, 1.3)) * env_exp(m, 0.012, 0.0002)
        mech[i:i + m] += a * clank
    x = 2.2 * nwave + 0.9 * hi + 0.9 * mid + 0.9 * thump + 0.25 * mech
    if space == "int":
        # Blacha kadłuba dzwoni (gęste mody), pogłos krótkiej metalowej rury.
        ring = modal(n, rng, plate_modes(rng, 180, 26, 0.09, 0.8)) * env_exp(n, 0.12, 0.002)
        x = x + 0.35 * ring * np.std(x) / (np.std(ring) + 1e-9)
        x = decorrelated_reverb(x, rng, 0.45, 0.55, 120, 7000, 0.003)[:n]
        x = filt(x, sos_lp(9000))
    elif space == "far":
        x = filt(2.0 * thump + mid + 0.4 * nwave, sos_lp(1800 * s))
        x = decorrelated_reverb(x, rng, 1.4, 0.8, 60, 2000, 0.03)[: int(1.5 * SR)]
    else:
        x = decorrelated_reverb(x, rng, 0.25, 0.12, 200, 9000, 0.002)[:n]
    x = softclip(norm_peak(x, 1.0), 2.2)
    return trim_tail(norm_peak(x, 0.9), -60)


def gen_guns() -> None:
    print("broń")
    for space in ("ext", "int", "far"):
        for v in range(5):
            nm = "m2_%s_%d" % (space, v)
            save("gun", nm, gun_shot(nm, rng_for(nm), 1.0, space))
    for v in range(3):
        nm = "m1919_int_%d" % v
        save("gun", nm, gun_shot(nm, rng_for(nm), 0.72, "int"))
    # Łuski .50 spadające na podłogę / do worka: brzęk mosiądzu.
    for v in range(6):
        rng = rng_for("brass_%d" % v)
        n = int(0.45 * SR)
        x = np.zeros(n)
        tb = 0.0
        for b in range(rng.integers(2, 5)):
            i = int(tb * SR)
            m = int(0.12 * SR)
            hit = modal(m, rng, [(rng.uniform(3200, 3600), 0.05, 1.0), (rng.uniform(5300, 6100), 0.03, 0.6),
                                 (rng.uniform(8200, 9800), 0.02, 0.35), (rng.uniform(1300, 1600), 0.02, 0.3)])
            x[i:i + m] += hit[: max(0, min(m, n - i))] * (0.7 ** b)
            tb += rng.uniform(0.05, 0.12) * (0.75 ** b)
        save("gun", "brass_%d" % v, trim_tail(norm_peak(x, 0.6)))
    # Przeładowanie (dźwignia napinania) i pusty zamek.
    rng = rng_for("m2_charge")
    n = int(0.6 * SR)
    x = np.zeros(n)
    for d, a in ((0.0, 0.6), (0.18, 0.5), (0.33, 1.0)):
        m = int(0.08 * SR)
        i = int(d * SR)
        c = modal(m, rng, plate_modes(rng, 900, 9, 0.02, 1.2)) * env_exp(m, 0.02, 0.0002)
        c += 0.4 * filt(rng.standard_normal(m), sos_bp(500, 6000)) * env_exp(m, 0.01)
        x[i:i + m] += a * c
    save("gun", "m2_charge", trim_tail(norm_peak(x, 0.8)))
    # Napęd wieżyczki (amplidyna/silnik Sperry): wycie zależne od prędkości.
    rng = rng_for("turret_motor")
    n = int(2.0 * SR)
    t = t_axis(n)
    tone = sum(a * np.sin(2 * np.pi * 150 * h * t + rng.uniform(0, 6)) for h, a in ((1, 1.0), (2, 0.4), (4, 0.5), (8, 0.25), (13, 0.15)))
    gears = periodic_noise(n, rng, band(600, 4000)) * (1 + 0.6 * np.sin(2 * np.pi * 37 * t))
    save("gun", "turret_motor", norm_rms(tone / np.std(tone) + 0.4 * gears, -20.0), loop=True)


# ================================================================ FLAK, WYBUCHY


def explosion(rng: np.random.Generator, dist: str, size: float = 1.0) -> np.ndarray:
    dur = {"near": 3.0, "mid": 3.5, "far": 4.0}[dist] * (0.8 + 0.4 * size)
    n = int(dur * SR)
    t = t_axis(n)
    # Fala uderzeniowa: N-fala o długości rosnącej z ładunkiem i odległością.
    w = {"near": 0.006, "mid": 0.011, "far": 0.02}[dist] * size
    nw = np.where(t < w, 1.0 - 2.0 * t / w, 0.0)
    nw[0] = 0
    nz = rng.standard_normal(n)
    crack = filt(nz, sos_bp(800, 12000)) * env_exp(n, 0.015 * size)
    boom = filt(nz, sos_bp(25, 300)) * env_exp(n, 0.35 * size, 0.004)
    # Toczące się echo/rumor (odbicia od chmur, ziemi): długi, ciemny ogon.
    roll = filt(rng.standard_normal(n), sos_bp(30, 180)) * env_exp(n, 1.0 * size, 0.15)
    roll *= 1 + 0.5 * filt(rng.standard_normal(n), sos_lp(6))
    if dist == "near":
        x = 3.0 * nw + 1.2 * crack + 1.6 * boom + 0.6 * roll
        # Odłamki świszczą obok (krótkie, szybkie przeloty).
        for k in range(rng.integers(5, 10)):
            i = int(rng.uniform(0.01, 0.25) * SR)
            m = int(0.06 * SR)
            whz = filt(rng.standard_normal(m), sos_bp(rng.uniform(1500, 3000), rng.uniform(5000, 9000))) * np.hanning(m)
            x[i:i + m] += 0.25 * whz
    elif dist == "mid":
        x = 1.6 * filt(nw, sos_lp(4000)) + 0.4 * filt(crack, sos_lp(3000)) + 1.8 * boom + 0.9 * roll
    else:
        x = 0.5 * filt(nw, sos_lp(600)) + 1.6 * filt(boom, sos_lp(160)) + 1.4 * roll
    x = decorrelated_reverb(x, rng, 2.5, 0.35 if dist == "near" else 0.6, 30, 3000, 0.02)[:n]
    x = softclip(norm_peak(x, 1.0), 2.5 if dist == "near" else 1.6)
    return trim_tail(norm_peak(x, 0.9), -55)


def gen_explosions() -> None:
    print("flak i wybuchy")
    for dist in ("near", "mid", "far"):
        for v in range(4):
            nm = "flak_%s_%d" % (dist, v)
            save("explosion", nm, explosion(rng_for(nm), dist, 1.0))
    for v in range(3):
        nm = "bomb_far_%d" % v
        rng = rng_for(nm)
        x = explosion(rng, "far", 1.8)
        # Seria bomb: kilka głuchych uderzeń w odstępach.
        y = np.zeros(len(x) + int(1.5 * SR))
        for k in range(rng.integers(2, 4)):
            i = int(rng.uniform(0, 1.2) * SR)
            y[i:i + len(x)] += x * rng.uniform(0.5, 1.0)
        save("explosion", nm, trim_tail(norm_peak(y, 0.9)))
    for v in range(2):
        nm = "explosion_air_%d" % v
        save("explosion", nm, explosion(rng_for(nm), "near", 1.9))
    # Odłamki bębniące o poszycie (po bliskim wybuchu).
    for v in range(4):
        rng = rng_for("shrapnel_%d" % v)
        n = int(1.2 * SR)
        x = np.zeros(n)
        count = rng.integers(12, 30)
        for k in range(count):
            i = int(rng.exponential(0.18) * SR) % int(0.9 * SR)
            m = int(0.06 * SR)
            p = modal(m, rng, plate_modes(rng, rng.uniform(900, 1800), 6, 0.02, 1.5)) * env_exp(m, 0.012, 0.0001)
            p += 0.6 * filt(rng.standard_normal(m), sos_hp(2500)) * env_exp(m, 0.003)
            x[i:i + m] += rng.uniform(0.2, 1.0) * p
        save("explosion", "shrapnel_%d" % v, trim_tail(norm_peak(x, 0.8)))


# ================================================================ TRAFIENIA, KONSTRUKCJA


def gen_damage() -> None:
    print("trafienia, uszkodzenia, konstrukcja")
    for v in range(6):
        # Pocisk/odłamek przebija blachę duralową 0,8-1 mm: trzask rozdarcia,
        # krótkie dzwonienie poszycia, szum przelotu.
        rng = rng_for("hit_%d" % v)
        n = int(0.6 * SR)
        t = t_axis(n)
        punch = filt(rng.standard_normal(n), sos_bp(1500, 12000)) * env_exp(n, 0.004)
        ring = modal(n, rng, plate_modes(rng, rng.uniform(350, 700), 18, 0.06, 1.1)) * env_exp(n, 0.07, 0.0003)
        thud = modal(n, rng, [(rng.uniform(90, 160), 0.03, 1.0)])
        x = 1.4 * punch + 0.7 * ring / (np.std(ring) + 1e-9) * 0.25 + 0.6 * thud
        save("damage", "hit_%d" % v, trim_tail(norm_peak(softclip(norm_peak(x, 1), 1.8), 0.85)))
    for v in range(3):
        # Ciężkie trafienie (20 mm, duży odłamek): zgniecenie, rozerwanie, grzechot.
        rng = rng_for("hit_heavy_%d" % v)
        n = int(1.5 * SR)
        crash = filt(rng.standard_normal(n), sos_bp(200, 9000)) * env_exp(n, 0.05, 0.0005)
        crash *= 1 + 0.8 * np.abs(filt(rng.standard_normal(n), sos_lp(60)))
        ring = modal(n, rng, plate_modes(rng, 220, 30, 0.2, 0.9)) * env_exp(n, 0.25, 0.001)
        boom = modal(n, rng, [(rng.uniform(55, 80), 0.12, 1.0)])
        x = crash + 0.4 * ring / (np.std(ring) + 1e-9) * 0.3 + 1.2 * boom
        x = decorrelated_reverb(x, rng, 0.6, 0.4, 100, 6000)[:n]
        save("damage", "hit_heavy_%d" % v, trim_tail(norm_peak(softclip(norm_peak(x, 1), 2.0), 0.9)))
    for v in range(5):
        # Trzeszczenie konstrukcji pod przeciążeniem: tarcie stick-slip nitów
        # i wręg (szereg impulsów o zmiennym tempie przez rezonanse blach).
        rng = rng_for("creak_%d" % v)
        dur = rng.uniform(0.6, 1.6)
        n = int(dur * SR)
        t = t_axis(n)
        rate = rng.uniform(25, 90) * (1 + 0.6 * np.sin(np.pi * t / dur))
        ph = np.cumsum(rate / SR)
        imp = np.zeros(n)
        idx = np.nonzero(np.diff(np.floor(ph)) > 0)[0]
        imp[idx] = rng.uniform(0.3, 1.0, len(idx))
        res = modal(int(0.15 * SR), rng, plate_modes(rng, rng.uniform(140, 300), 14, 0.05, 0.7))
        x = lin_conv(imp, res) * np.sin(np.pi * t / dur) ** 0.7
        x = filt(x, sos_bp(80, 5000))
        save("damage", "creak_%d" % v, trim_tail(norm_peak(x, 0.7)))
    # Pożar: w strumieniu powietrza ryk jak palnik (zewnątrz), w kabinie trzaski.
    rng = rng_for("fire_roar")
    n = 5 * SR
    roar = periodic_noise(n, rng, lambda f: band(40, 3000, 1)(f) * pink(f))
    flutter = 1 + 0.5 * filt_loop(rng.standard_normal(n), sos_lp(8)) * 6
    x = roar * np.clip(flutter, 0.2, 3)
    save("damage", "fire_roar", norm_rms(filt_loop(x, sos_hp(30)), -18.0), loop=True)
    rng = rng_for("fire_crackle")
    base = periodic_noise(n, rng, lambda f: band(80, 1200, 1)(f) * pink(f)) * 0.4
    cr = np.zeros(n)
    for k in range(rng.integers(160, 260)):
        put_impulse(cr, rng.uniform(0, n / SR), rng.uniform(0.2, 1.0) ** 2)
    crk = filt(rng.standard_normal(int(0.01 * SR)), sos_bp(1500, 10000)) * env_exp(int(0.01 * SR), 0.0015)
    x = base + 3.0 * circ_conv(cr, crk)
    save("damage", "fire_crackle", norm_rms(x, -20.0), loop=True)
    # Syk: tlen (wysoki, ostry), hydraulika (mgła oleju, niższy, bulgotanie).
    for nm, lo, hi, flut in (("hiss_oxygen", 3000, 14000, 0.15), ("hiss_hydraulic", 700, 7000, 0.4), ("hiss_fuel", 400, 5000, 0.3)):
        rng = rng_for(nm)
        n = 4 * SR
        x = periodic_noise(n, rng, band(lo, hi, 2))
        x *= 1 + flut * filt_loop(rng.standard_normal(n), sos_lp(15)) * 8
        save("damage", nm, norm_rms(x, -22.0), loop=True)
    # Łuk elektryczny: buczenie 400 Hz (sieć AC) i trzaski wyładowań.
    rng = rng_for("arc_buzz")
    n = 3 * SR
    t = t_axis(n)
    buzz = np.sign(np.sin(2 * np.pi * 400 * t)) * 0.3 + np.sin(2 * np.pi * 800 * t) * 0.2
    gate = (filt_loop(rng.standard_normal(n), sos_lp(20)) > 0.0).astype(float)
    gate = filt_loop(gate, sos_lp(200))
    crack = np.zeros(n)
    for k in range(250):
        put_impulse(crack, rng.uniform(0, 3), rng.uniform(0.3, 1.0))
    ck = filt(rng.standard_normal(int(0.004 * SR)), sos_hp(2000)) * env_exp(int(0.004 * SR), 0.0008)
    x = (buzz * gate + 1.5 * circ_conv(crack, ck) * gate)
    save("damage", "arc_buzz", norm_rms(x, -20.0), loop=True)
    # Gaśnica CO2: uderzenie zaworu, ostry syk z oszronieniem, wybrzmienie.
    rng = rng_for("co2_burst")
    n = int(2.5 * SR)
    t = t_axis(n)
    e = np.minimum(1, t / 0.03) * np.exp(-np.maximum(0, t - 0.9) / 0.4)
    x = filt(rng.standard_normal(n), sos_bp(500, 12000)) * e
    x[: int(0.05 * SR)] += modal(int(0.05 * SR), rng, plate_modes(rng, 800, 6, 0.01))
    save("damage", "co2_burst", trim_tail(norm_peak(x, 0.8)))


# ================================================================ WIATR, ZIEMIA


def gen_wind() -> None:
    print("opływ i ziemia")
    # Opływ z zewnątrz (kamera przy samolocie): szeroki szum z porywami.
    rng = rng_for("wind_ext")
    n = 8 * SR
    gust = 1 + 0.35 * filt_loop(rng.standard_normal(n), sos_lp(0.8)) * 25
    x = periodic_noise(n, rng, lambda f: band(60, 9000, 1)(f) * pink(f) ** 0.7) * np.clip(gust, 0.3, 2.5)
    save("wind", "wind_ext", norm_rms(x, -20.0), loop=True)
    # Opływ kadłuba od środka: niski szum, dudnienie poszycia, świst szczelin.
    rng = rng_for("wind_cabin")
    rumble = periodic_noise(n, rng, lambda f: band(25, 700, 2)(f) * pink(f))
    hiss = periodic_noise(n, rng, band(1500, 6000, 2)) * 0.15
    whistle = periodic_noise(n, rng, lambda f: np.exp(-((f - 1150) / 25) ** 2) + 0.6 * np.exp(-((f - 2310) / 40) ** 2))
    whistle *= np.clip(1 + 0.8 * filt_loop(rng.standard_normal(n), sos_lp(0.5)) * 30, 0, 3)
    x = rumble + hiss + 0.12 * whistle
    save("wind", "wind_cabin", norm_rms(x, -20.0), loop=True)
    # Otwarte okno burtowe / właz / komora bombowa: łopot (buffeting) 5-30 Hz i ryk.
    rng = rng_for("wind_opening")
    buff = 1 + 0.9 * filt_loop(rng.standard_normal(n), sos_bp(4, 25)) * 6
    roar = periodic_noise(n, rng, lambda f: band(30, 6000, 1)(f) * pink(f) ** 0.9)
    x = roar * np.clip(buff, 0.1, 3) + 0.6 * periodic_noise(n, rng, band(15, 90, 2)) * np.clip(buff, 0, 3)
    save("wind", "wind_opening", norm_rms(x, -18.0), loop=True)
    # Gwizd przestrzelin w poszyciu (krawędzie dziur): wąskie pasma, zmienne.
    rng = rng_for("hole_whistle")
    n = 6 * SR
    x = np.zeros(n)
    for f0 in (820, 1370, 2050, 2900):
        x += periodic_noise(n, rng, lambda f, f0=f0: np.exp(-((f - f0) / (f0 * 0.012)) ** 2)) * rng.uniform(0.4, 1)
    x *= np.clip(1 + 0.6 * filt_loop(rng.standard_normal(n), sos_lp(1.5)) * 15, 0, 3)
    save("wind", "hole_whistle", norm_rms(x, -22.0), loop=True)
    # Toczenie kół po betonie (opony, amortyzatory, dudnienie konstrukcji).
    rng = rng_for("tire_roll")
    n = 4 * SR
    t = t_axis(n)
    road = periodic_noise(n, rng, lambda f: band(30, 2500, 2)(f) * pink(f))
    joints = np.zeros(n)
    for k in range(16):
        put_impulse(joints, k * 0.25 + rng.normal(0, 0.01), rng.uniform(0.6, 1.0))
    jk = modal(int(0.15 * SR), rng, [(45, 0.05, 1.0), (110, 0.03, 0.5)])
    x = road + 1.8 * circ_conv(joints, jk) / 0.2
    save("wind", "tire_roll", norm_rms(filt_loop(x, sos_hp(25)), -20.0), loop=True)
    # Przyziemienie: pisk opon (krótki chirp) i uderzenie amortyzatorów.
    for v in range(3):
        rng = rng_for("touchdown_%d" % v)
        n = int(1.2 * SR)
        t = t_axis(n)
        f = rng.uniform(900, 1300) * (1 - 0.25 * t)
        squeal = np.sin(2 * np.pi * np.cumsum(f) / SR) * env_exp(n, 0.12, 0.01) * (1 + 0.4 * rng.standard_normal(n) * 0.2)
        squeal += 0.5 * filt(rng.standard_normal(n), sos_bp(1500, 6000)) * env_exp(n, 0.1, 0.01)
        thump = modal(n, rng, [(rng.uniform(40, 60), 0.15, 1.0), (rng.uniform(90, 130), 0.08, 0.5)])
        thump += 0.6 * filt(rng.standard_normal(n), sos_lp(400)) * env_exp(n, 0.08)
        x = 0.5 * squeal + 1.2 * thump
        x += 0.25 * modal(n, rng, plate_modes(rng, 200, 15, 0.1)) * env_exp(n, 0.2)
        save("wind", "touchdown_%d" % v, trim_tail(norm_peak(x, 0.9)))
    rng = rng_for("brake_squeal")
    n = 3 * SR
    t = t_axis(n)
    x = sum(np.sin(2 * np.pi * f * t + 2.0 * np.sin(2 * np.pi * 5 * t)) * a for f, a in ((1900, 1.0), (3800, 0.3), (5700, 0.15)))
    x *= np.clip(1 + filt_loop(rng.standard_normal(n), sos_lp(3)) * 20, 0, 2)
    save("wind", "brake_squeal", norm_rms(x, -24.0), loop=True)


# ================================================================ MECHANIZMY, KOKPIT, ZAŁOGA


def dc_motor(name: str, f_rot: float, n_seg: int, gear_rattle: float, dur: float = 2.0) -> None:
    """Silnik prądu stałego 24 V z przekładnią: obroty, komutator, przekładnia."""
    rng = rng_for(name)
    n = int(dur * SR)
    t = t_axis(n)
    f_rot = round(f_rot * dur) / dur
    tone = sum(a * np.sin(2 * np.pi * f_rot * h * t + rng.uniform(0, 6)) for h, a in ((1, 0.6), (2, 1.0), (3, 0.3)))
    comm = sum(a * np.sin(2 * np.pi * f_rot * n_seg * h * t + rng.uniform(0, 6)) for h, a in ((1, 0.5), (2, 0.2)))
    brush = periodic_noise(n, rng, band(1500, 8000, 2)) * (1 + 0.6 * np.sin(2 * np.pi * f_rot * n_seg * t))
    gear = periodic_noise(n, rng, band(300, 3000, 2)) * (1 + 0.8 * np.sin(2 * np.pi * f_rot / 4 * t))
    x = tone / np.std(tone) + 0.4 * comm / np.std(comm) + 0.25 * brush + gear_rattle * gear
    save("mech", name, norm_rms(x, -20.0), loop=True)


def click(rng: np.random.Generator, f0: float, tau: float, snap: float, n_s: float = 0.15) -> np.ndarray:
    n = int(n_s * SR)
    x = modal(n, rng, plate_modes(rng, f0, 10, tau, 1.4)) * env_exp(n, tau, 0.00008)
    x += snap * filt(rng.standard_normal(n), sos_hp(3000)) * env_exp(n, 0.0008)
    return x


def gen_mech() -> None:
    print("mechanizmy, kokpit, radio, załoga")
    dc_motor("door_motor", 60.0, 12, 0.6)
    dc_motor("gear_motor", 75.0, 14, 0.8)
    dc_motor("flap_motor", 90.0, 12, 0.5)
    # Przetwornica (dynamotor) radiostacji: wysokie wycie i szczotki.
    dc_motor("dynamotor", 75.0, 24, 0.15, 3.0)
    # Szum odbiornika (słuchawki radiooperatora): szum, trzaski atmosferyczne, gwizdy.
    rng = rng_for("radio_static")
    n = 6 * SR
    t = t_axis(n)
    hiss = periodic_noise(n, rng, band(300, 3200, 3))
    cr = np.zeros(n)
    for k in range(90):
        put_impulse(cr, rng.uniform(0, 6), rng.uniform(0.3, 1.0) ** 2)
    crk = filt(rng.standard_normal(int(0.02 * SR)), sos_bp(300, 3000)) * env_exp(int(0.02 * SR), 0.004)
    het = np.sin(2 * np.pi * (round(900 * 6) / 6 + 40 * np.sin(2 * np.pi * t / 6)) * t) * 0.08
    x = hiss + 4 * circ_conv(cr, crk) + het
    save("mech", "radio_static", norm_rms(x, -24.0), loop=True)
    # Końcowe uderzenie drzwi komory / zamek podwozia.
    for nm, f0, tau in (("door_stop", 160, 0.12), ("gear_lock", 230, 0.09)):
        rng = rng_for(nm)
        n = int(0.8 * SR)
        x = modal(n, rng, plate_modes(rng, f0, 20, tau, 1.0)) * env_exp(n, tau * 1.5, 0.0005)
        x += 1.5 * modal(n, rng, [(rng.uniform(50, 70), 0.06, 1.0)])
        x += 0.6 * filt(rng.standard_normal(n), sos_bp(200, 4000)) * env_exp(n, 0.01)
        save("mech", nm, trim_tail(norm_peak(x, 0.85)))
    # Zwolnienie bomby: trzask zaczepu (zapadka), szczęk, zjazd/obrót.
    for v in range(4):
        rng = rng_for("bomb_release_%d" % v)
        n = int(0.7 * SR)
        x = np.zeros(n)
        x[: int(0.15 * SR)] += click(rng, 1400, 0.02, 1.0)
        m = int(0.4 * SR)
        clunk = modal(m, rng, plate_modes(rng, 300, 14, 0.05)) * env_exp(m, 0.06, 0.0005)
        i = int(0.025 * SR)
        x[i:i + m] += 0.8 * clunk
        x += 0.4 * filt(rng.standard_normal(n), sos_bp(60, 400)) * env_exp(n, 0.08, 0.02)
        save("mech", "bomb_release_%d" % v, trim_tail(norm_peak(x, 0.8)))
    # Przełączniki kokpitu (dźwigniowe, z przeskokiem), przyciski, pokrętła.
    for v in range(4):
        rng = rng_for("switch_%d" % v)
        x = np.zeros(int(0.15 * SR))
        a = click(rng, rng.uniform(2200, 2800), 0.006, 0.8)
        b = click(rng, rng.uniform(1700, 2300), 0.01, 1.2)
        x += 0.35 * a
        j = int(rng.uniform(0.004, 0.009) * SR)
        x[j:] += b[: len(x) - j]
        save("mech", "switch_%d" % v, trim_tail(norm_peak(x, 0.6)))
    for v in range(3):
        rng = rng_for("button_%d" % v)
        save("mech", "button_%d" % v, trim_tail(norm_peak(click(rng, rng.uniform(1300, 1700), 0.008, 0.3), 0.45)))
    for v in range(3):
        rng = rng_for("detent_%d" % v)
        save("mech", "detent_%d" % v, trim_tail(norm_peak(click(rng, rng.uniform(2800, 3500), 0.004, 0.5, 0.06), 0.4)))
    # Dźwignie przepustnic/obrotów: tarcie w kwadrancie (pętla, głośność od ruchu).
    rng = rng_for("lever_friction")
    n = 2 * SR
    x = periodic_noise(n, rng, band(300, 5000, 2)) * np.clip(1 + filt_loop(rng.standard_normal(n), sos_lp(30)) * 10, 0.2, 2.5)
    save("mech", "lever_friction", norm_rms(x, -26.0), loop=True)
    # Kroki: buty na podłodze z blachy/sklejki, kładce komory, w tunelu.
    for v in range(8):
        rng = rng_for("step_%d" % v)
        n = int(0.35 * SR)
        heel = modal(n, rng, [(rng.uniform(70, 110), 0.03, 1.0), (rng.uniform(180, 260), 0.02, 0.5)])
        scuff = filt(rng.standard_normal(n), sos_bp(400, 5000)) * env_exp(n, 0.02, 0.003)
        panel = modal(n, rng, plate_modes(rng, rng.uniform(260, 420), 14, 0.04, 1.0)) * env_exp(n, 0.05)
        x = 1.2 * heel + 0.5 * scuff + 0.3 * panel / (np.std(panel) + 1e-9) * 0.2
        # Toe: drugi, słabszy kontakt.
        j = int(rng.uniform(0.04, 0.07) * SR)
        x[j:] += 0.4 * x[: n - j]
        save("crew", "step_%d" % v, trim_tail(norm_peak(x, 0.6)))
    for v in range(4):
        rng = rng_for("step_catwalk_%d" % v)
        n = int(0.4 * SR)
        x = modal(n, rng, plate_modes(rng, rng.uniform(150, 220), 18, 0.08, 0.9)) * env_exp(n, 0.1, 0.0005)
        x += 1.0 * modal(n, rng, [(rng.uniform(60, 90), 0.04, 1.0)])
        x += 0.3 * filt(rng.standard_normal(n), sos_bp(300, 4000)) * env_exp(n, 0.015)
        save("crew", "step_catwalk_%d" % v, trim_tail(norm_peak(x, 0.6)))
    rng = rng_for("crawl")
    n = 3 * SR
    x = periodic_noise(n, rng, band(200, 4000, 1)) * np.clip(filt_loop(rng.standard_normal(n), sos_lp(3)) * 25 + 0.5, 0, 2)
    save("crew", "crawl", norm_rms(x, -26.0), loop=True)
    for v in range(2):
        rng = rng_for("body_fall_%d" % v)
        n = int(1.0 * SR)
        x = 1.5 * modal(n, rng, [(rng.uniform(55, 75), 0.08, 1.0), (rng.uniform(120, 170), 0.05, 0.6)])
        x += 0.6 * filt(rng.standard_normal(n), sos_bp(150, 3000)) * env_exp(n, 0.05)
        x += 0.25 * modal(n, rng, plate_modes(rng, 200, 18, 0.15)) * env_exp(n, 0.2)
        x = decorrelated_reverb(x, rng, 0.4, 0.3, 100, 5000)[:n]
        save("crew", "body_fall_%d" % v, trim_tail(norm_peak(x, 0.8)))


# ================================================================ manifest


def write_manifest() -> None:
    # Dokleja wpisy z istniejących plików (generowanie tylko części grup).
    import json
    old: dict = {}
    cache = os.path.join(OUT, "manifest.json")
    if os.path.exists(cache):
        with open(cache) as f:
            old = json.load(f)
    old.update(_written)
    with open(cache, "w") as f:
        json.dump(old, f, indent=1, sort_keys=True)
    lines = [
        "## Wygenerowane przez tools/gen_audio.py — nie edytować ręcznie.",
        "## id -> {path, loop, length [s], rpm (warstwy silnika: obroty odniesienia)}.",
        "class_name AudioManifest",
        "extends RefCounted",
        "",
        "const SOUNDS: Dictionary = {",
    ]
    for k in sorted(old):
        e = old[k]
        parts = ['"path": "%s"' % e["path"], '"loop": %s' % ("true" if e["loop"] else "false"), '"length": %s' % e["length"]]
        for extra in ("rpm", "load"):
            if extra in e:
                parts.append('"%s": %s' % (extra, float(e[extra])))
        lines.append('\t&"%s": {%s},' % (k, ", ".join(parts)))
    lines.append("}")
    lines.append("")
    with open(MANIFEST, "w") as f:
        f.write("\n".join(lines))


GROUPS = {"engine": gen_engine, "gun": gen_guns, "explosion": gen_explosions, "damage": gen_damage,
          "wind": gen_wind, "mech": gen_mech}

if __name__ == "__main__":
    args = sys.argv[1:]
    if "--wav" in args:
        i = args.index("--wav")
        _wav_dir = os.path.abspath(args[i + 1])
        del args[i:i + 2]
    for g in (args or list(GROUPS)):
        GROUPS[g]()
    write_manifest()
