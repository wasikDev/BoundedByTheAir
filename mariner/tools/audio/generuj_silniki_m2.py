#!/usr/bin/env python3
"""Pętle silników (assets/audio/silniki/) i strzały M2 .50 wersja B (assets/audio/m2/), 2026-12-22.

Użycie: python3 generuj_silniki_m2.py [silniki] [m2]
Wymaga numpy, scipy i ffmpeg (libvorbis). Warstwa trzasku w strzałach pochodzi z nagrania CC0 (qubodup, freesound 183656),
czytanego z wersji plików m2_ext_near_* sprzed tej zmiany (commit BAZA), żeby skrypt nie mieszał własnych wyników.
"""
import os, subprocess, sys
from concurrent.futures import ProcessPoolExecutor
import numpy as np, scipy.signal as S
from silnik_r2600 import fs, silnik, zewn, kabina, lp, hp
from m2_50 import strzal, ogon

TU = os.path.dirname(os.path.abspath(__file__))
AUDIO = os.path.normpath(os.path.join(TU, '../../game/assets/audio'))
BAZA = '5f52f3a'

# obroty -> obciążenie (lekki gaz, mocny gaz); te same liczby są w Gra/DzwiekSilniki.cs
OBROTY = {700: (.05, None), 1000: (.07, None), 1400: (.12, .35), 1800: (.14, .50),
          2200: (.18, .68), 2500: (.20, .85), 2800: (.25, 1.0)}
RMS_PETLI = -18.0        # dBFS, jak dawne nagrania silnika
NAKLADKA = int(.3 * fs)  # styk pętli
ROZBIEG = fs             # sekunda na rozbieg filtrów i pogłosu


def zapisz(x, sciezka):
    subprocess.run(['ffmpeg', '-v', 'error', '-y', '-f', 'f32le', '-ar', str(fs), '-ac', '1', '-i', '-',
                    '-c:a', 'libvorbis', '-q:a', '5', '-bitexact', sciezka],
                   input=np.clip(x, -1, 1).astype(np.float32).tobytes(), check=True)


def wczytaj_ogg(dane):
    r = subprocess.run(['ffmpeg', '-v', 'error', '-i', '-', '-ac', '1', '-ar', str(fs), '-f', 'f32le', '-'],
                       input=dane, capture_output=True, check=True)
    return np.frombuffer(r.stdout, np.float32).astype(float)


def rozjasnij_kabine(x):
    """Odwrotność filtru szyny „Samolot” w kabinie (2,2 kHz), do 5 kHz: tłumienie kadłuba jest już w pętli."""
    f = np.fft.rfftfreq(len(x), 1 / fs)
    return np.fft.irfft(np.fft.rfft(x) * (1 + (np.minimum(f, 5000) / 2200) ** 2), len(x))


def petla(zad):
    obr, obc, nazwa = zad
    # wielokrotność 8 cykli = 16 obrotów wału = 9 obrotów śmigła: wszystko wraca do tej samej fazy
    cykli = 8 * max(1, round(6.0 * obr / 120 / 8))
    n = round(cykli * 120 / obr * fs)
    dl = ROZBIEG + n + NAKLADKA
    czesci = silnik(np.full(dl, cykli * 120 * fs / n), np.full(dl, float(obc)), okres=n)
    for persp, f in (('zewn', zewn), ('kab', kabina)):
        y = f(*czesci)
        if persp == 'kab':
            y = rozjasnij_kabine(y)
        y = y[ROZBIEG:]
        w = np.linspace(0, 1, NAKLADKA)
        p = y[:n].copy()
        p[:NAKLADKA] = p[:NAKLADKA] * np.sin(w * np.pi / 2) ** 2 + y[n:n + NAKLADKA] * np.cos(w * np.pi / 2) ** 2
        p *= 10 ** (RMS_PETLI / 20) / p.std()
        s = np.abs(p)
        p = np.where(s > .7, np.sign(p) * (.7 + .25 * np.tanh((s - .7) / .25)), p)
        zapisz(p, f'{AUDIO}/silniki/r2600_{persp}_{nazwa}.ogg')


def silniki():
    os.makedirs(f'{AUDIO}/silniki', exist_ok=True)
    zad = [(o, l, f'{o}_{g}') for o, para in OBROTY.items() for l, g in zip(para, ('lekko', 'mocno')) if l is not None]
    with ProcessPoolExecutor(min(4, os.cpu_count() or 1)) as p:
        list(p.map(petla, zad))


def notch(x, f, q=5):
    b, a = S.iirnotch(f, q, fs=fs)
    return S.lfilter(b, a, x)


def dawny(nazwa):
    r = subprocess.run(['git', '-C', TU, 'show', f'{BAZA}:mariner/game/assets/audio/m2/{nazwa}.ogg'], capture_output=True, check=True)
    return wczytaj_ogg(r.stdout)


def energia(xs):
    return np.mean([(x ** 2).sum() for x in xs])


# plik w grze -> (perspektywa syntezy, pierwsze ziarno, filtr trzasku Hz)
M2 = {'turret': ('strzelec', 1, None), 'ext_near': ('strzelec', 101, None),
      'cab_near': ('kadlub', 1, 900), 'ext_far': ('daleko', 1, 1500)}
OGON = {'ext_near': ('strzelec', .10), 'cab_near': ('kadlub', .09), 'ext_far': ('daleko', .22)}


def m2():
    trzask = []
    for i in range(12):
        r = notch(notch(hp(dawny(f'm2_ext_near_{i}'), 700), 6200), 12400)
        trzask.append(r / np.abs(r).max())
    for plik, (persp, ziarno, fc) in M2.items():
        strzaly = []
        for i in range(12):
            y = .8 * strzal(ziarno + i, persp)
            r = trzask[i] if fc is None else lp(trzask[i], fc, 2)
            m = min(len(r), len(y))
            y[:m] += .45 * r[:m]
            strzaly.append(y / np.abs(y).max())
        # ta sama energia strzału co dotąd: głośność ustawiona w Strzelanie.cs (WzmHuku) dalej pasuje
        k = np.sqrt(energia([dawny(f'm2_{plik}_{i}') for i in range(12)]) / energia(strzaly))
        print(f'{plik}: szczyt {20 * np.log10(k):.1f} dBFS')
        for i, y in enumerate(strzaly):
            zapisz(y * k, f'{AUDIO}/m2/m2_{plik}_{i}.ogg')
        if plik in OGON:
            q, g = OGON[plik]
            for i in range(3):
                zapisz(ogon(3 + i, q) * g * k, f'{AUDIO}/m2/m2_{plik}_tail_{i}.ogg')


if __name__ == '__main__':
    co = sys.argv[1:] or ['silniki', 'm2']
    if 'silniki' in co:
        silniki()
    if 'm2' in co:
        m2()
