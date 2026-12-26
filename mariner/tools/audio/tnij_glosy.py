"""Głosy radia (ElevenLabs eleven_v4, 2026-12-20) -> pojedyncze kawałki .ogg do gry (assets/audio/glosy/<glos>/).
Każdy głos nagrano JEDNYM ujęciem: wszystkie kwestie i cyfry po kolei, oddzielone [long pause]. Tu dzielimy je po ciszy
(ffmpeg silencedetect, próg dobrany na głos) i sprawdzamy, że liczba kawałków zgadza się z listą nazw.
Kawałki są czyste (bez filtra radia): pasmo słuchawek, szum i zniekształcenie dokłada gra (szyna „Sluchawki”).
--probki <katalog>: dodatkowo składa przykładowe nadania z filtrem radia (mp3 do odsłuchu).
Użycie: python3 tnij_glosy.py <katalog z wieza.mp3, patrol.mp3, tender.mp3> <assets/audio/glosy> [--probki <katalog>]"""
import sys, os, re, subprocess, numpy as np

FS = 22050
CYFRY = ['0', '1', '2', '3', '4', '5', '6', '7', '8', '9']
GLOSY = {
    # plik: (próg ciszy w s, nazwy kawałków po kolei)
    'wieza': (0.45, ['wywolanie', 'wiatr', 'wezly', 'cisnienie', 'start', 'w_powietrzu', 'morze', 'wodowanie',
                     'niezidentyfikowany', 'alarm', 'iff_swoi', 'iff_odwolanie'] + CYFRY +
              ['morze_1', 'morze_2', 'morze_3', 'morze_4', 'morze_5', 'morze_6']),
    'patrol': (0.55, ['patrol_0', 'patrol_1', 'patrol_2a', 'patrol_2b', 'patrol_2c', 'patrol_3'] + CYFRY),
    'tender': (0.50, ['tender_0', 'tender_1a', 'tender_1b'] + CYFRY),
    # interkom (etap 2): krótkie przerwy, więc granice wskazane czasem początku następnej kwestii (znaczniki słów z ElevenLabs)
    'mechanik': (0.25, ['silnik_1_pracuje', 'silnik_2_pracuje', 'silnik_1_nie_zaskoczyl', 'silnik_2_nie_zaskoczyl',
                        'silnik_1_zgasl', 'silnik_2_zgasl', 'silnik_1_zatarty', 'silnik_2_zatarty', 'pozar_silnika_1',
                        'pozar_silnika_2', 'pozar_silnika_ugaszony', 'bezpiecznik', 'bezpiecznik_trzyma', 'agregat',
                        'rozruch_1', 'rozruch_2', 'kuchnia'],
                 [2.40, 4.32, 6.40, 8.68, 10.60, 12.53, 15.84, 19.44, 22.16, 24.96, 26.80, 28.56, 30.88, 32.48, 35.52, 38.48]),
    'strzelec': (0.25, ['mysliwce'] + [f'godzina_{h}' for h in range(1, 13)] + ['wyzej', 'poziom', 'nizej', 'dostajemy',
                        'zestrzelony_1', 'zestrzelony_2', 'odlatuje', 'ranny', 'zabity'],
                 [2.243, 3.523, 4.803, 6.289, 7.443, 8.723, 10.209, 11.443, 12.849, 14.003, 15.409, 16.643, 18.186, 19.294,
                  20.003, 21.196, 23.81, 26.07, 28.392, 30.143, 32.716]),
    'bombardier': (0.25, ['bomby', 'bomby_pudlo', 'bomby_drzwi', 'torpeda_trafila', 'torpeda_pudlo', 'cel_tonie',
                          'pozar_0', 'pozar_1', 'pozar_2', 'pozar_3', 'pozar_ugaszony', 'woda', 'przeciek_uszczelniony',
                          'toniemy', 'radar'],
                   [2.56, 7.152, 10.08, 13.2, 15.267, 18.32, 21.04, 23.76, 26.40, 28.88, 30.704, 34.0, 36.64, 40.8]),
    # oficer odpraw w bazie (2026-12-26): zdania składa Sim/Odprawa.cs
    'oficer': (0.2, ['dzien', 'wieczor', 'sektor', 'od_bazy', 'mile_38', 'mile_43', 'mile_49', 'mile_54', 'mile_59',
                      'lot_n', 'lot_ne', 'lot_e', 'lot_se', 'lot_s', 'lot_sw', 'lot_w', 'lot_nw', 'wywiad', 'atol_mili', 'atol_aur',
                      'radio', 'atak', 'pogoda_0', 'pogoda_1', 'pogoda_2', 'pogoda_3', 'wiatr', 'stopni', 'wezlow', 'iff',
                      'iff_koniec', 'koniec'] + CYFRY,
               [7.109, 13.602, 15.642, 17.671, 20.116, 22.637, 25.231, 27.837, 30.371, 32.159, 34.071, 35.832, 37.835, 39.603,
                41.680, 43.436, 45.435, 52.210, 59.798, 64.695, 75.484, 86.040, 90.279, 93.965, 98.605, 103.787, 105.001,
                106.167, 108.679, 111.257, 114.378, 121.876, 123.007, 124.043, 125.002, 126.057, 127.040, 128.012, 129.000,
                130.046, 130.815]),
    # oficer: omówienie po locie (2026-12-26), osobne ujęcie; które zdania padną, wybiera Sim/OmowienieOficera.cs
    'oficer_omowienie': (0.7, ['om_powrot', 'om_dumbo', 'om_zatopiony', 'om_uszkodzony', 'om_chybiony', 'om_zaniechany', 'om_bez_meldunku',
                               'om_brak_kontaktu', 'om_wynik_radiem', 'om_zabity', 'om_zabici', 'om_ranni', 'om_wodowanie_1', 'om_wodowanie_2',
                               'om_wodowanie_3', 'om_wodowanie_4', 'om_na_morzu', 'om_samolot_stracony', 'om_radio', 'om_radar', 'om_nawigator',
                               'om_mechanik', 'om_ocena_1', 'om_ocena_2', 'om_ocena_3', 'om_ocena_4', 'om_koniec']),
    # emocje załogi (2026-12-26): osobne ujęcie tym samym głosem, plik <glos>_emocje.mp3 -> ten sam katalog głosu
    'strzelec_emocje': (0.25, ['emo_strach_1', 'emo_strach_2', 'emo_zlosc', 'emo_zastygl', 'emo_strata', 'emo_radosc',
                               'emo_ulga', 'emo_przybity', 'emo_spokoj'],
                        [3.635, 7.285, 10.854, 15.175, 19.291, 22.491, 27.304, 29.78]),
    'mechanik_emocje': (0.25, ['emo_strach', 'emo_zlosc', 'emo_zastygl', 'emo_ulga', 'emo_spokoj'],
                        [3.659, 6.529, 10.61, 14.823]),
    'bombardier_emocje': (0.25, ['emo_strach', 'emo_zlosc', 'emo_zastygl', 'emo_strata', 'emo_radosc', 'emo_pudlo',
                                 'emo_ulga', 'emo_kawa', 'emo_przybity', 'emo_spokoj'],
                          [3.787, 7.497, 11.984, 15.547, 18.551, 21.793, 24.912, 28.388, 31.368]),
}

def wczytaj(p):
    r = subprocess.run(['ffmpeg', '-v', 'quiet', '-i', p, '-ac', '1', '-ar', str(FS), '-f', 'f32le', '-'], capture_output=True, check=True)
    return np.frombuffer(r.stdout, np.float32).astype(np.float64)

def cisze(p, min_dl):
    r = subprocess.run(['ffmpeg', '-hide_banner', '-i', p, '-af', f'silencedetect=n=-40dB:d={min_dl}', '-f', 'null', '-'],
                       capture_output=True, text=True)
    s = [float(x) for x in re.findall(r'silence_start: ([0-9.]+)', r.stderr)]
    e = [float(x) for x in re.findall(r'silence_end: ([0-9.]+)', r.stderr)]
    return list(zip(s, e))

def zapisz(sciezka, x, fs=FS, fmt=('-c:a', 'libvorbis', '-q:a', '5')):
    x = np.clip(x, -1, 1).astype(np.float32)
    subprocess.run(['ffmpeg', '-v', 'quiet', '-y', '-f', 'f32le', '-ar', str(fs), '-ac', '1', '-i', '-', *fmt, sciezka],
                   input=x.tobytes(), check=True)

def tnij(we, wy):
    kawalki = {}
    for glos, (prog, nazwy, *wsk) in GLOSY.items():
        p = os.path.join(we, glos + '.mp3')
        if not os.path.exists(p): continue
        glos = glos.removesuffix('_emocje').removesuffix('_omowienie')
        x = wczytaj(p)
        c = [g for g in cisze(p, prog) if g[0] > 0.05]
        if wsk:   # z każdej wskazanej granicy bierzemy najbliższą ciszę (cisze w środku zdania odpadają)
            c = [min(c, key=lambda g: abs(t - g[1])) for t in wsk[0]]   # cisza kończy się tam, gdzie zaczyna się następna kwestia
            if len(set(c)) != len(c): sys.exit(f'{glos}: dwie granice trafiły w tę samą ciszę')
        granice, t = [], 0.0
        for s, e in c:
            granice.append((t, s)); t = e
        granice.append((t, len(x) / FS))
        granice = [g for g in granice if g[1] - g[0] > 0.12]
        if len(granice) != len(nazwy):
            sys.exit(f'{glos}: {len(granice)} kawałków, a nazw {len(nazwy)} — popraw próg ciszy')
        os.makedirs(os.path.join(wy, glos), exist_ok=True)
        szczyt = np.abs(x).max()
        for (a, b), n in zip(granice, nazwy):
            k = x[max(0, int((a - 0.04) * FS)):int((b + 0.06) * FS)].copy()
            f = int(0.012 * FS)
            k[:f] *= np.linspace(0, 1, f); k[-f:] *= np.linspace(1, 0, f)
            k *= 0.7 / szczyt                      # jeden poziom na cały głos (kawałki składane w zdania)
            kawalki[(glos, n)] = k
            zapisz(os.path.join(wy, glos, n + '.ogg'), k)
        print(glos, ' '.join(f'{n}={b - a:.2f}' for (a, b), n in zip(granice, nazwy)))
    return kawalki

# ---- próbki do odsłuchu: te same zdania, które składa gra (Gra/GlosRadia.cs), z filtrem radia ----
def liczba(glos, s): return [(glos, ch) for ch in s if ch.isdigit()]

def radio(x, rng, szum_poz=0.035):
    """Przybliżenie szyny „Sluchawki” z gry: pasmo 300–3000 Hz, nasycenie, szum, trzask blokady szumów na końcu."""
    przerwa = np.zeros(int(0.08 * FS))
    x = np.concatenate([przerwa, x, przerwa])
    tmp = '/tmp/_radio_we.wav'
    zapisz(tmp, x, fmt=('-c:a', 'pcm_f32le'))
    r = subprocess.run(['ffmpeg', '-v', 'quiet', '-i', tmp, '-af',
                        'highpass=f=300:poles=2,highpass=f=300:poles=2,lowpass=f=3000:poles=2,lowpass=f=3000:poles=2,'
                        'volume=6dB,asoftclip=type=tanh,volume=-4dB', '-f', 'f32le', '-'], capture_output=True, check=True)
    y = np.frombuffer(r.stdout, np.float32).astype(np.float64)
    szum = rng.normal(0, szum_poz, len(y))
    szum = np.convolve(szum, np.ones(3) / 3, 'same')
    y = y + szum
    ogon = rng.normal(0, 0.25, int(0.09 * FS)) * np.linspace(1, 0, int(0.09 * FS))   # „pssst” po puszczeniu przycisku
    return np.concatenate([y, ogon, np.zeros(int(0.5 * FS))])

def probki(k, wy):
    os.makedirs(wy, exist_ok=True)
    rng = np.random.default_rng(3)
    z = lambda lista: np.concatenate([k[c] for c in lista])
    W = lambda n: ('wieza', n)
    zdania = {
        '1_wieza_zgoda_na_start': [W('wywolanie'), W('wiatr')] + liczba('wieza', '270') + liczba('wieza', '15') + [W('wezly'), W('cisnienie')] + liczba('wieza', '2992') + [W('start')],
        '2_wieza_w_powietrzu': [W('w_powietrzu')],
        '3_wieza_zgoda_na_wodowanie': [W('wywolanie'), W('wiatr')] + liczba('wieza', '090') + liczba('wieza', '12') + [W('wezly'), W('morze'), W('morze_3'), W('cisnienie')] + liczba('wieza', '2988') + [W('wodowanie')],
        '4_wieza_niezidentyfikowany': [W('niezidentyfikowany')],
        '5_baza_alarm_i_odwolanie': [W('alarm'), W('iff_odwolanie')],
        '6_patrol_cisnienie_wiatr': [('patrol', 'patrol_2a')] + liczba('patrol', '2990') + [('patrol', 'patrol_2b')] + liczba('patrol', '080') + liczba('patrol', '14') + [('patrol', 'patrol_2c')],
        '7_patrol_mysliwce': [('patrol', 'patrol_1')],
        '8_tender_powrot': [('tender', 'tender_1a')] + liczba('tender', '100') + liczba('tender', '8') + [('tender', 'tender_1b')],
    }
    for n, lista in zdania.items():
        zapisz(os.path.join(wy, n + '.mp3'), radio(z(lista), rng), fmt=('-c:a', 'libmp3lame', '-q:a', '4'))
    print('próbki:', ', '.join(zdania))
    # etap 2: interkom (ciszej szum), kilka meldunków po kolei jak w grze
    M, S, B = (lambda n: ('mechanik', n)), (lambda n: ('strzelec', n)), (lambda n: ('bombardier', n))
    interkom = {
        '9_interkom_rozruch': [[M('rozruch_1')], [M('silnik_1_pracuje')], [M('rozruch_2')], [M('silnik_2_nie_zaskoczyl')], [M('silnik_2_pracuje')], [M('agregat')]],
        '10_interkom_atak_zero': [[S('mysliwce'), S('godzina_10'), S('wyzej')], [S('dostajemy')], [B('pozar_3')], [S('ranny')], [S('zestrzelony_1')], [S('odlatuje')], [B('pozar_ugaszony')]],
        '11_interkom_awarie': [[M('pozar_silnika_1')], [M('silnik_1_zatarty')], [M('pozar_silnika_ugaszony')], [M('bezpiecznik')], [M('bezpiecznik_trzyma')], [B('woda')], [B('przeciek_uszczelniony')], [B('radar')]],
        '12_interkom_atak_na_okret': [[B('bomby_drzwi')], [B('bomby')], [B('torpeda_trafila')], [B('cel_tonie')], [M('kuchnia')], [B('toniemy')]],
    }
    for n, nadania in interkom.items():
        czesci = [radio(z(l), rng, 0.012) for l in nadania if all(c in k for c in l)]
        zapisz(os.path.join(wy, n + '.mp3'), np.concatenate(czesci), fmt=('-c:a', 'libmp3lame', '-q:a', '4'))
    print('próbki interkomu:', ', '.join(interkom))

if __name__ == '__main__':
    k = tnij(sys.argv[1], sys.argv[2])
    if '--probki' in sys.argv: probki(k, sys.argv[sys.argv.index('--probki') + 1])
