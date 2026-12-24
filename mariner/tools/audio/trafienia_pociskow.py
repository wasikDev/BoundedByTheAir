"""Osobny dźwięk trafienia dla każdego rodzaju pocisku (2026-12-24) -> assets/audio/trafienia/<rodzaj>_<n>.ogg, mono 44,1 kHz.
Podstawa: nagranie biblioteka/trafienie.ogg (i zero_wybuch.ogg dla pocisków wybuchowych) przestrojone i przefiltrowane, do tego
warstwy z syntezy: niski odzew poszycia, podmuch, sypiące się odłamki, rykoszet. Barwy, czasy i proporcje zgadnięte.
Wymaga numpy, scipy, ffmpeg. Użycie: python3 trafienia_pociskow.py <game/assets/audio>"""
import os, subprocess, sys
import numpy as np
from scipy.signal import butter, sosfilt

FS = 44100
ILE = 3


def wczytaj(p):
    r = subprocess.run(['ffmpeg', '-v', 'error', '-i', p, '-ac', '1', '-ar', str(FS), '-f', 'f32le', '-'], capture_output=True, check=True)
    x = np.frombuffer(r.stdout, np.float32).astype(np.float64)
    return x / np.abs(x).max()


def zapisz(p, x):
    subprocess.run(['ffmpeg', '-v', 'error', '-y', '-f', 'f32le', '-ar', str(FS), '-ac', '1', '-i', '-', '-map_metadata', '-1', '-fflags', '+bitexact',
                    '-flags:a', '+bitexact', '-c:a', 'libvorbis', '-q:a', '5', p], input=x.astype(np.float32).tobytes(), check=True)


def stroj(x, k):
    """Wysokość × k (i krócej o tyle samo)."""
    return np.interp(np.arange(int(len(x) / k)) * k, np.arange(len(x)), x)


def filtr(x, typ, f):
    return sosfilt(butter(2, f, typ, fs=FS, output='sos'), x)


def zanik(n, tau):
    return np.exp(-np.arange(n) / FS / tau)


def drgania(los, n, tony, tau):
    """Blacha dzwoni: kilka nieharmonicznych tonów, wyższe gasną szybciej."""
    t = np.arange(n) / FS
    return sum((1 / (i + 1)) * np.sin(2 * np.pi * f * (0.96 + 0.08 * los.random()) * t + los.random() * 6.28) * np.exp(-t / (tau / (1 + 0.5 * i))) for i, f in enumerate(tony))


def szum(los, n, typ, f, tau):
    y = filtr(los.standard_normal(n), typ, f)
    return y / np.abs(y).max() * zanik(n, tau)


def grzechot(los, n, ile, od, do, tony, tau):
    """Drobne uderzenia odłamków w blachę, rozsypane w czasie."""
    y = np.zeros(n)
    for _ in range(ile):
        a = int((od + (do - od) * los.random() ** 1.6) * FS)
        m = min(n - a, int(0.09 * FS))
        if m > 0:
            y[a:a + m] += (0.25 + 0.75 * los.random()) * (drgania(los, m, [f * (0.7 + 0.7 * los.random()) for f in tony], tau) + szum(los, m, 'highpass', 2500, 0.004))
    return y / max(1e-9, np.abs(y).max())


def zloz(n, *warstwy):
    y = np.zeros(n)
    for waga, x in warstwy:
        m = min(n, len(x))
        y[:m] += waga * x[:m]
    return y


def dzwieki(rodzaj, los, uderz, wybuch):
    S = lambda s: int(s * FS)
    v = 0.94 + 0.12 * los.random()
    # kadłub to duży cienki bęben: po każdym uderzeniu słychać niski ton poszycia, tym niższy i dłuższy, im cięższy pocisk
    beben = lambda n, tony, tau: drgania(los, n, tony, tau) * np.minimum(1, np.arange(n) / FS / 0.002)
    if rodzaj == 'km77':            # lekki pocisk przez cienki dural: suche „tok” z krótkim odzewem blachy
        n = S(0.26); u = stroj(uderz, 1.25 * v)
        return zloz(n, (0.8, filtr(u, 'lowpass', 5000) * zanik(len(u), 0.045)), (0.6, beben(n, [210, 390, 730], 0.05)), (0.12, drgania(los, n, [2300, 3650], 0.02)))
    if rodzaj == 'km132':           # ciężki km: twarde, niskie łupnięcie w kadłub
        n = S(0.6); u = stroj(uderz, 0.85 * v)
        return zloz(n, (0.8, u * zanik(len(u), 0.1)), (1.0, beben(n, [118, 214, 395], 0.11)), (0.8, szum(los, n, 'lowpass', 180, 0.06)))
    if rodzaj == 'dzialko20':       # wybuch tuż za blachą: trzask, huk w brzuch, garść odłamków
        n = S(1.2); u = stroj(uderz, 0.7 * v); w = stroj(wybuch, 1.35 * v)
        return zloz(n, (0.7, u), (0.9, w * zanik(len(w), 0.2)), (1.2, beben(n, [72, 131, 236], 0.2)), (1.0, szum(los, n, 'lowpass', 120, 0.14)), (0.13, grzechot(los, n, 9, 0.06, 0.5, [1500, 2600], 0.02)))
    if rodzaj == 'dzialko25':       # dwa razy cięższy pocisk: głęboki huk, rozrywana blacha, długi grzechot
        n = S(1.9); u = stroj(uderz, 0.55 * v); w = stroj(wybuch, 0.95 * v); t = np.arange(n) / FS
        rwie = szum(los, n, 'bandpass', [250, 1100], 0.22) * (0.5 + 0.5 * np.sin(2 * np.pi * 27 * t + 3 * np.sin(39 * t)))
        return zloz(n, (0.7, u), (1.0, w * zanik(len(w), 0.35)), (1.5, beben(n, [51, 88, 163], 0.36)), (1.2, szum(los, n, 'lowpass', 80, 0.28)), (0.35, rwie), (0.13, grzechot(los, n, 17, 0.1, 1.1, [1100, 2100], 0.025)))
    if rodzaj == 'odlamek':         # poszarpany kawałek stali, wolniejszy: szorstki brzęk i zgrzyt, bez huku
        n = S(0.34)
        return zloz(n, (1.0, grzechot(los, n, 4, 0.0, 0.07, [1150, 1870, 3100], 0.03)), (0.45, szum(los, n, 'bandpass', [700, 2400], 0.05)), (0.5, beben(n, [260, 470], 0.05)))
    if rodzaj == 'nasz_zero':       # nasze .50 w duralu Zero, z daleka: suchy trzask i cichy puf masy zapalającej
        n = S(0.35); u = filtr(stroj(uderz, 1.15 * v), 'lowpass', 3800)
        return zloz(n, (0.9, u * zanik(len(u), 0.08)), (0.5, szum(los, n, 'bandpass', [250, 1200], 0.06)))
    if rodzaj == 'nasz_okret':      # nasze .50 w grubej stali burty: dzwoni długo, rykoszet odlatuje
        n = S(1.0); t = np.arange(n) / FS
        f = 1500 + 1700 * np.exp(-t / 0.22)
        gwizd = np.sin(2 * np.pi * np.cumsum(f * v + 60 * np.sin(2 * np.pi * 31 * t)) / FS) * np.minimum(1, t / 0.03) * np.exp(-t / 0.22)
        return zloz(n, (0.6, filtr(uderz, 'highpass', 400) * zanik(len(uderz), 0.03)), (0.7, drgania(los, n, [540, 1130, 1890, 2960], 0.28)), (0.22 * los.random() + 0.05, gwizd))
    raise ValueError(rodzaj)


# głośność (RMS najgłośniejszych 50 ms, dBFS): kolejność od odłamka do 25 mm
POZIOM = {'km77': -16, 'km132': -12, 'dzialko20': -8.5, 'dzialko25': -7, 'odlamek': -17, 'nasz_zero': -14, 'nasz_okret': -14}


def poziom(x):
    m = int(0.05 * FS)
    return 20 * np.log10(np.sqrt(np.convolve(x ** 2, np.ones(m) / m).max()))


if __name__ == '__main__':
    kat = sys.argv[1]
    uderz, wybuch = (wczytaj(os.path.join(kat, 'biblioteka', p)) for p in ('trafienie.ogg', 'zero_wybuch.ogg'))
    # wybuch od pierwszego uderzenia, bez ciszy na początku
    wybuch = wybuch[max(0, int(np.argmax(np.abs(wybuch) > 0.3)) - 100):]
    os.makedirs(os.path.join(kat, 'trafienia'), exist_ok=True)
    for nr, (rodzaj, cel) in enumerate(POZIOM.items()):
        for i in range(ILE):
            x = dzwieki(rodzaj, np.random.default_rng(100 * nr + i), uderz, wybuch)
            x = filtr(x, 'highpass', 30)
            k = int(0.25 * len(x)); x[-k:] *= np.linspace(1, 0, k) ** 2
            x *= 10 ** ((cel - poziom(x)) / 20)
            x = np.where(np.abs(x) > 0.6, np.sign(x) * (0.6 + 0.35 * np.tanh((np.abs(x) - 0.6) / 0.35)), x)   # miękkie ograniczenie szczytów do 0,95
            zapisz(os.path.join(kat, 'trafienia', f'{rodzaj}_{i}.ogg'), x)
            w = np.abs(np.fft.rfft(x)) ** 2; f = np.fft.rfftfreq(len(x), 1 / FS)
            print(f'{rodzaj}_{i}: {len(x) / FS:.2f} s, poziom {poziom(x):.1f} dB, szczyt {np.abs(x).max():.2f}, środek widma {(w * f).sum() / w.sum():.0f} Hz')
