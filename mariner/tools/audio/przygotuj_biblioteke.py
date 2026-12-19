"""Biblioteka dźwięków (ElevenLabs, 2026-12-19) -> mono .ogg do gry (assets/audio/biblioteka/).
Pętle: poziom RMS wyrównany; tam, gdzie styk nie był czysty, przycięcie + przenikanie końca w początek.
Jednorazowe: szczyt -3 dBFS. Kliknięcia i kroki: wycięte pojedyncze uderzenia z nagrań serii.
Użycie: python3 przygotuj_biblioteke.py <katalog biblioteki> <katalog wyjścia>"""
import sys, os, subprocess, numpy as np
FS = 44100
B, OUT = sys.argv[1], sys.argv[2]
os.makedirs(OUT, exist_ok=True)
S, K, O = B + '/silniki/', B + '/kabina_woda/', B + '/otoczenie_walka/'
EL = 'ElevenLabs_audio_elevenlabs-sound-effects-v3_'

def wczytaj(p):
    r = subprocess.run(['ffmpeg', '-v', 'quiet', '-i', p, '-ac', '1', '-ar', str(FS), '-f', 'f32le', '-'], capture_output=True, check=True)
    return np.frombuffer(r.stdout, np.float32).astype(np.float64)

def zapisz(nazwa, x):
    x = np.clip(x, -1, 1).astype(np.float32)
    subprocess.run(['ffmpeg', '-v', 'quiet', '-y', '-f', 'f32le', '-ar', str(FS), '-ac', '1', '-i', '-', '-c:a', 'libvorbis', '-q:a', '4',
                    os.path.join(OUT, nazwa + '.ogg')], input=x.tobytes(), check=True)

def rms_db(x): return 20 * np.log10(np.sqrt((x ** 2).mean()) + 1e-12)

def petla(nazwa, plik, rms=-18.0, od=0.0, do=None, przenik=0.0):
    x = wczytaj(plik)
    a, b = int(od * FS), (len(x) if do is None else int(do * FS))
    x = x[a:b]
    if przenik > 0:
        n = int(przenik * FS)
        w = np.linspace(0, 1, n)
        glowa = x[:n] * w + x[-n:] * (1 - w)
        x = np.concatenate([glowa, x[n:-n]])
    x = x * 10 ** ((rms - rms_db(x)) / 20)
    pk = np.abs(x).max()
    if pk > 0.95: x *= 0.95 / pk          # bez przesterowania (kilka plików miało szczyty > 0 dBFS)
    zapisz(nazwa, x)

def raz(nazwa, plik, szczyt=-3.0, od=0.0, do=None, wygas=0.05):
    x = wczytaj(plik)
    x = x[int(od * FS):(len(x) if do is None else int(do * FS))].copy()
    n = int(wygas * FS)
    if n > 0: x[-n:] *= np.linspace(1, 0, n)
    x *= 10 ** (szczyt / 20) / (np.abs(x).max() + 1e-12)
    zapisz(nazwa, x)

def wytnij(nazwa, plik, poczatki, dl, szczyt=-3.0):
    x = wczytaj(plik)
    for k, t in enumerate(poczatki):
        a = max(0, int((t - 0.01) * FS)); y = x[a:a + int(dl * FS)].copy()
        n = int(0.004 * FS); y[:n] *= np.linspace(0, 1, n)
        m = int(dl * 0.5 * FS); y[-m:] *= np.linspace(1, 0, m) ** 2
        y *= 10 ** (szczyt / 20) / (np.abs(y).max() + 1e-12)
        zapisz(f'{nazwa}_{k}', y)

# silniki: pętle tej samej wysokości (pomiar 80–100 Hz w każdej), więc trzy barwy strojone obrotami w grze
petla('silnik_jalowy', S + '06_engine_ext_0800rpm_loop.mp3')
petla('silnik_przelot', S + '10_engine_ext_2100rpm_loop.mp3')
petla('silnik_start', S + '12_engine_ext_2600rpm_loop.mp3')
petla('silnik_szarpie', S + '25_engine_damaged_rough_loop.mp3')
petla('silnik_przerywa', S + '24_engine_misfire_loop.mp3')
petla('smiglo_nisko', S + '16_propeller_low_loop.mp3')
petla('smiglo_srednio', S + '17_propeller_medium_loop.mp3')
petla('smiglo_wysoko', S + '18_propeller_high_loop.mp3')
petla('smiglo_wiatrak', S + '27_propeller_windmilling_loop.mp3')
raz('silnik_rozrusznik', S + '01_engine_starter.mp3', -4, 0.05, 7.6)
raz('silnik_zaskok', S + '02_engine_ignition.mp3', -4, 0.12, 7.9)
raz('silnik_zaskok_cieply', S + '04_engine_warm_start.mp3', -4, 0.08, 9.7)
raz('silnik_wylaczenie', S + '23_engine_shutdown.mp3', -4, 0.1, 9.0)
raz('silnik_awaria', S + '26_engine_failure.mp3', -3, 0.2, 11.4)
raz('choragiewka', S + '28_propeller_feathering.mp3', -6, 0.09, 9.6)
# woda, kadłub, wiatr
petla('woda_postoj', O + EL + 'Flying boat flo_2026-12-18T07_43_44.mp3', -20)
petla('woda_kolowanie', K + 'taxi_water.wav', -20)
petla('woda_slizg', K + EL + 'Flying boat hul_2026-12-16T20_55_30.mp3', -18)
raz('woda_uderzenie', K + EL + 'Hard flying boa_2026-12-16T20_55_34.mp3', -2, 0.14, 2.2, 0.3)
petla('kadlub_skrzyp', K + 'flex.wav', -22)
petla('wiatr_kabina', K + 'wind_cabin.wav.mp3', -18)
petla('wiatr_zewn', O + EL + 'Loud wind rushi_2026-12-18T07_37_59.mp3', -18)
# mechanizmy kabiny: pojedyncze uderzenia z nagrań serii (początki z detekcji energii)
wytnij('klik_dzwignia', K + 'lever_detent.wav', [0.334], 0.45)
wytnij('klik_zapadka', K + 'selector.wav', [0.294, 0.474, 0.908], 0.16)
wytnij('klik_tik', K + 'knob.wav', [0.095, 0.284, 0.459, 0.634], 0.12)
petla('wolant', K + 'yoke.wav', -24)
petla('kolumna', K + 'column.wav', -24)
petla('pompa_elektryczna', K + 'Pompa elektryczna.mp3', -24)
petla('klapy', K + 'Ruch klap.mp3', -22)
# kroki: 4 pojedyncze z nagrania „Boots walking … (2)” (czyste, co ~1,1 s)
wytnij('krok', O + EL + 'Boots walking o_2026-12-18T07_56_56 (2).mp3', [0.963, 2.025, 3.223, 4.24], 0.42, -6)
# wyciek paliwa i iskry: nagrania z ciszą na końcach -> przycięte i zapętlone przenikaniem
petla('paliwo_wyciek', O + EL + 'Aviation fuel l_2026-12-18T07_57_10.mp3', -26, 1.0, 7.1, 0.4)
petla('iskry', O + EL + 'Sparks fizzing _2026-12-18T07_42_13.mp3', -24, 0.55, 4.5, 0.3)
raz('zwarcie', O + EL + 'Short electrica_2026-12-18T07_41_56.mp3', -4, 0.05, 1.0)
# --- partia 2 (2026-12-19): reszta syntezy na nagrania + zdarzenia walki ---
def auto(nazwa, plik, dl, szczyt=-3.0, wygas=None):
    # od pierwszego miejsca 30 dB pod szczytem, dl sekund
    x = wczytaj(plik); h = int(0.005 * FS)
    e = np.array([np.abs(x[i:i + h]).max() for i in range(0, len(x) - h, h)])
    a = max(0, int(np.argmax(e > e.max() * 10 ** (-30 / 20))) * h - int(0.005 * FS))
    y = x[a:a + int(dl * FS)].copy()
    n = int((wygas if wygas else dl * 0.3) * FS); y[-n:] *= np.linspace(1, 0, n) ** 2
    y *= 10 ** (szczyt / 20) / (np.abs(y).max() + 1e-12)
    zapisz(nazwa, y)
auto('klik_przelacznik_0', K + EL + 'A single short _2026-12-16T21_47_58.mp3', 0.30)
auto('klik_przycisk_0', K + EL + 'Short engagemen_2026-12-16T21_34_46.mp3', 0.25)
auto('klik_oslona_0', K + EL + 'Hollow metal ha_2026-12-16T21_32_27.mp3', 0.60)
auto('wlaz', O + EL + 'Heavy metal hat_2026-12-18T07_44_01.mp3', 1.2)
auto('meldunek', K + 'Przeka#U017anik.mp3', 0.35, -6)
auto('trafienie', O + EL + 'Heavy WWII airc_2026-12-18T07_39_08.mp3', 0.45)
raz('trzask_konstrukcji', O + EL + 'Aircraft hull r_2026-12-18T07_44_01.mp3', -2, 0.25, 7.6, 0.8)
auto('zero_wybuch', O + EL + 'Heavy torpedo d_2026-12-18T07_41_04.mp3', 3.5, -2)
auto('zero_plusk', O + EL + 'Distant deep un_2026-12-18T07_40_25.mp3', 5.0, -3)
auto('wybuch_odlegly', O + EL + 'Distant muffled_2026-12-18T07_35_08.mp3', 7.0, -3)   # 2026-12-19: wybuchy bomb/torped z daleka
raz('zero_spada', O + EL + 'Falling WWII ae_2026-12-18T07_39_34.mp3', -3, 0.0, 5.2, 0.6)
raz('alarm', O + EL + 'WWII-era alarm _2026-12-18T07_42_55.mp3' if os.path.exists(O + EL + 'WWII-era alarm _2026-12-18T07_42_55.mp3') else [f for f in [O + n for n in os.listdir(O)] if 'WWII-era alarm' in f][0], -4, 0.72, 7.0, 0.6)
petla('naprawa', O + EL + 'Metal tools and_2026-12-18T07_43_42.mp3', -22, 0.97, 2.44, 0.15)
print('gotowe:', len(os.listdir(OUT)), 'plików')

# pogoda (2026-12-19, Gra/DzwiekPogoda.cs): deszcz na poszyciu w kabinie, ulewa na zewnątrz, grzmot
petla('deszcz_kadlub', O + EL + 'Rain on aluminu_2026-12-18T07_32_33.mp3', rms=-20.0, przenik=0.5)
petla('deszcz_zewn', O + EL + 'Heavy rain fall_2026-12-18T07_32_25.mp3', rms=-20.0, przenik=0.5)
raz('grzmot', O + EL + 'Loud thundercla_2026-12-18T07_36_13.mp3', szczyt=-2.0, wygas=1.0)
