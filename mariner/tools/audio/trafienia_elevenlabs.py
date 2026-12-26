"""Dźwięki trafień z ElevenLabs (2026-12-24): surowe <rodzaj>_v<n>.mp3 -> game/assets/audio/trafienia/<rodzaj>_<0..2>.ogg, mono 44,1 kHz.
Tylko cięcie, wygaszenie i wyrównanie głośności, bez dokładanej syntezy. Wybór ujęć i długości: UJECIA.
Wymaga numpy, scipy, ffmpeg. Użycie: python3 trafienia_elevenlabs.py <katalog z mp3> <katalog trafienia>"""
import os, subprocess, sys
import numpy as np
from scipy.signal import butter, sosfilt

FS = 44100

# rodzaj: (trzy ujęcia, najdłuższy czas w s, głośność = RMS najgłośniejszych 50 ms w dBFS)
UJECIA = {
    'km77': ((1, 3, 4), 0.5, -16),
    'km132': ((1, 2, 3), 0.8, -12),
    'dzialko20': ((1, 2, 4), 1.6, -8.5),
    'dzialko25': ((1, 3, 4), 2.4, -7),
    'odlamek': ((2, 3, 4), 0.6, -17),
    'szyba': ((1, 2, 3), 1.2, -15),
    'szyba_duza': ((1, 2), 2.3, -12),
    'nasz_zero': ((1, 2, 3), 0.5, -14),
    'nasz_okret': ((1, 2, 4), 1.5, -14),
}


def wczytaj(p):
    r = subprocess.run(['ffmpeg', '-v', 'error', '-i', p, '-ac', '1', '-ar', str(FS), '-f', 'f32le', '-'], capture_output=True, check=True)
    return np.frombuffer(r.stdout, np.float32).astype(np.float64)


def zapisz(p, x):
    subprocess.run(['ffmpeg', '-v', 'error', '-y', '-f', 'f32le', '-ar', str(FS), '-ac', '1', '-i', '-', '-map_metadata', '-1', '-fflags', '+bitexact',
                    '-flags:a', '+bitexact', '-c:a', 'libvorbis', '-q:a', '5', p], input=x.astype(np.float32).tobytes(), check=True)


def rms(x, ms):
    m = int(ms * FS / 1000)
    return np.sqrt(np.convolve(x ** 2, np.ones(m) / m, 'same'))


def poziom(x):
    return 20 * np.log10(rms(x, 50).max())


def wytnij(x, czas):
    """Od pierwszego uderzenia (14 dB pod szczytem), żeby dźwięk nie spóźniał się za błyskiem."""
    e = rms(x, 2)
    od = max(0, int(np.argmax(e > e.max() * 0.2)) - int(0.002 * FS))
    x = x[od:od + int(czas * FS)].copy()
    n = int(0.001 * FS); x[:n] *= np.linspace(0, 1, n)
    k = int(0.3 * len(x)); x[-k:] *= np.linspace(1, 0, k) ** 2
    return x


def przetworz(ujecia_wg_rodzaju, skad, dokad):
    for rodzaj, (ujecia, czas, cel) in ujecia_wg_rodzaju.items():
        for i, u in enumerate(ujecia):
            x = sosfilt(butter(2, 30, 'highpass', fs=FS, output='sos'), wczytaj(os.path.join(skad, f'{rodzaj}_v{u}.mp3')))
            x = wytnij(x, czas)
            # miękkie ograniczenie szczytów do 0,95 zabiera głośność, stąd kilka przybliżeń
            wzm = 10 ** ((cel - poziom(x)) / 20)
            for _ in range(6):
                y = x * wzm
                y = np.where(np.abs(y) > 0.6, np.sign(y) * (0.6 + 0.35 * np.tanh((np.abs(y) - 0.6) / 0.35)), y)
                wzm *= min(1.3, 10 ** ((cel - poziom(y)) / 20))
            zapisz(os.path.join(dokad, f'{rodzaj}_{i}.ogg'), y)
            print(f'{rodzaj}_{i} (v{u}): {len(y) / FS:.2f} s, poziom {poziom(y):.1f} dB, ścięte {np.mean(np.abs(y) > 0.6) * 100:.1f} %, wzmocnienie {20 * np.log10(wzm):.0f} dB')


if __name__ == '__main__':
    przetworz(UJECIA, *sys.argv[1:3])
