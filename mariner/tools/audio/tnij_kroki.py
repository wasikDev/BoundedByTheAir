"""Kroki po lądzie (ElevenLabs eleven_text_to_sound_v3, 2026-12-27, 57 kredytów) → pojedyncze kroki .ogg do gry.
Każde podłoże to jedno nagranie z kilkoma krokami; tu znajdujemy początki kroków, tniemy, wyciszamy końce i wyrównujemy głośność
do dawnych kroków w kadłubie (krok_0.ogg). Surowe nagrania: pliki projektu pbm3d/baza/kroki/.
Użycie: python3 tnij_kroki.py <katalog z koral.mp3, deski.mp3, …> <assets/audio/biblioteka>"""
import sys, subprocess, numpy as np

FS = 44100
# podłoże: (próg początku względem szczytu, najmniejszy odstęp kroków s, długość s, ile zostawić, głośność wobec kroku w kadłubie dB)
POD = {"koral": (.30, .60, .50, 5, 0), "deski": (.30, .60, .42, 5, 1), "beton": (.25, .60, .30, 5, -2), "trawa": (.30, .75, .60, 4, -4), "woda": (.35, .55, .75, 3, 0)}


def czytaj(p):
    return np.frombuffer(subprocess.run(["ffmpeg", "-v", "error", "-i", p, "-ac", "1", "-ar", str(FS), "-f", "f32le", "-"], capture_output=True, check=True).stdout, np.float32).copy()


def zapisz(x, p):
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "f32le", "-ar", str(FS), "-ac", "1", "-i", "-", "-c:a", "libvorbis", "-q:a", "5", p], input=x.astype(np.float32).tobytes(), check=True)


def moc(x):      # głośność: najgłośniejsze 100 ms
    return np.sqrt(np.convolve(x ** 2, np.ones(4410) / 4410, "same").max())


def ogon(x, wej=.004, wyj=.12):
    a, b = int(wej * FS), int(wyj * FS); x[:a] *= np.linspace(0, 1, a); x[-b:] *= np.linspace(1, 0, b) ** 2; return x


zr, wy = sys.argv[1:3]; wz = moc(czytaj(f"{wy}/krok_0.ogg"))
for n, (pr, od, dl, ile, db) in POD.items():
    x = czytaj(f"{zr}/{n}.mp3"); e = np.sqrt(np.convolve(x ** 2, np.ones(882) / 882, "same")); g = pr * np.sort(e)[int(.995 * len(e))]
    pocz, i = [], 0
    while i < len(e):
        if e[i] > g: pocz.append(max(0, i - int(.03 * FS))); i += int(od * FS)
        else: i += 1
    kaw = [x[p:p + int(dl * FS)] for p in pocz if p + dl * FS <= len(x)]
    kaw = sorted(kaw, key=moc, reverse=True)[:ile]
    for k, y in enumerate(kaw):
        y = ogon(y.copy()); y *= wz * 10 ** (db / 20) / moc(y); y = np.tanh(y / .95) * .95; zapisz(y, f"{wy}/krok_{n}_{k}.ogg")
    print(n, len(pocz), "kroków, zapisane", len(kaw), [round(p / FS, 2) for p in pocz])
x = czytaj(f"{zr}/lawka.mp3"); y = ogon(x[int(1.12 * FS):int(2.35 * FS)].copy(), .05, .3); zapisz(y * wz * .8 / moc(y), f"{wy}/siada_lawka.ogg")
