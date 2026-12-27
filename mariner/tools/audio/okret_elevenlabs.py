"""Dźwięki uzbrojenia niszczyciela z ElevenLabs (2026-12-26): surowe <rodzaj>_v<n>.mp3 -> game/assets/audio/okret/<rodzaj>_<0..2>.ogg.
Cięcie, wygaszenie i głośność jak w trafienia_elevenlabs.py. Użycie: python3 okret_elevenlabs.py <katalog z mp3> <katalog okret>"""
import sys
from trafienia_elevenlabs import przetworz

# rodzaj: (ujęcia, najdłuższy czas w s, głośność = RMS najgłośniejszych 50 ms w dBFS)
UJECIA = {
    'okr127': ((1, 2, 3), 3.4, -8),
    'roz_blisko': ((1, 2, 3), 2.2, -7),
    'roz_daleko': ((1, 2), 2.8, -10),
    'okr25': ((1, 2, 3), 0.6, -10),
    'okr13': ((1, 2, 3), 0.45, -12),
    'magazyn': ((1,), 7.9, -7),
}

if __name__ == '__main__':
    przetworz(UJECIA, *sys.argv[1:3])
