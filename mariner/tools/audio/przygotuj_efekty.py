"""Efekty z ElevenLabs, etap 3 (2026-12-20, eleven_text_to_sound_v3, pętle z trybem loop) -> mono .ogg w assets/audio/biblioteka/.
Pętle: poziom RMS wyrównany (−18 dBFS jak w bibliotece), jednorazowe: szczyt −3 dBFS. Surowe pliki: pbm3d/efekty_elevenlabs/.
Użycie: python3 przygotuj_efekty.py <katalog z mp3> <assets/audio/biblioteka>"""
import sys, os, subprocess, numpy as np
FS = 44100
PETLE = {'ogien_silnik': -16.0, 'ogien_kadlub': -18.0, 'gasnica': -16.0, 'woda_przeciek': -18.0, 'pompa_zezowa': -20.0}
RAZ = {'torpeda_wybuch': -3.0}

def wczytaj(p):
    r = subprocess.run(['ffmpeg', '-v', 'quiet', '-i', p, '-ac', '1', '-ar', str(FS), '-f', 'f32le', '-'], capture_output=True, check=True)
    return np.frombuffer(r.stdout, np.float32).astype(np.float64)

def zapisz(p, x):
    subprocess.run(['ffmpeg', '-v', 'quiet', '-y', '-f', 'f32le', '-ar', str(FS), '-ac', '1', '-i', '-', '-c:a', 'libvorbis', '-q:a', '4', p],
                   input=np.clip(x, -1, 1).astype(np.float32).tobytes(), check=True)

we, wy = sys.argv[1], sys.argv[2]
for n, rms in PETLE.items():
    x = wczytaj(os.path.join(we, n + '.mp3'))
    x *= 10 ** ((rms - 20 * np.log10(np.sqrt((x ** 2).mean()) + 1e-12)) / 20)
    if np.abs(x).max() > 0.95: x *= 0.95 / np.abs(x).max()
    styk = abs(x[-1] - x[0])
    zapisz(os.path.join(wy, n + '.ogg'), x)
    print(f'{n}: pętla {len(x) / FS:.1f} s, skok na styku {styk:.3f}')
for n, pk in RAZ.items():
    x = wczytaj(os.path.join(we, n + '.mp3'))
    x *= 10 ** (pk / 20) / np.abs(x).max()
    f = int(0.05 * FS); x[-f:] *= np.linspace(1, 0, f)
    zapisz(os.path.join(wy, n + '.ogg'), x)
    print(f'{n}: {len(x) / FS:.1f} s')
