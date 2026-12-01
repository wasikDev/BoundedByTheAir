#!/usr/bin/env python3
"""Mosiądz na modelach Rodin (partia 6) w ciepłym świetle wnętrza wychodził
blady: import (import_rodin_props.py) zostawia chropowatość >= 0,6 i ściemnia
kolor, a łuski .50 w taśmie i worku mają w teksturze metaliczność ok. 0,5.

Narzędzie poprawia tekstury w miejscu, tylko na pikselach mosiądzu (odcień
żółto-pomarańczowy, nasycenie i jasność powyżej progów, maska miękka):
- kolor bazowy: jaśniejszy i bardziej nasycony (metal w PBR ma kolor odbicia,
  mosiądz ok. sRGB 0,80/0,62/0,30),
- metaliczność (kanał B tekstury metallicRoughness) do 0,95,
- chropowatość (kanał G) do 0,32 (polerowane łuski).
Płótno, skóra i czarna farba (BC-433) zostają bez zmian.

Użycie (pliki GLB z teksturami JPEG/PNG w buforze):
    python3 tools/warm_rodin_brass.py <plik.glb> <nazwa> [<nazwa> ...]
Materiał wybierany po nazwie "Rodin_<nazwa>" (interior_details.glb); plik
z jednym materiałem (źródła details/rodin/<nazwa>.glb) poprawiany w całości.
Raz poprawiony plik dostaje w "extras" materiału znacznik, więc ponowne
uruchomienie go pomija.
"""
import io
import json
import struct
import sys

import numpy as np
from PIL import Image

MARK = "warm_brass_v1"
HUE = (0.06, 0.15)       # odcień mosiądzu (0..1), miękkie zbocza 0,02; khaki teczki ~0,14-0,16
SAT_MIN, VAL_MIN = 0.22, 0.22
ALBEDO_GAIN = 1.45       # jasność mosiądzu
SAT_GAIN = 1.15
METAL, ROUGH = 0.95, 0.32


def _ramp(x, a, b):
    return np.clip((x - a) / (b - a), 0.0, 1.0)


def brass_mask(rgb):
    hsv = np.asarray(Image.fromarray(rgb).convert("HSV")).astype(np.float32) / 255.0
    h, s, v = hsv[..., 0], hsv[..., 1], hsv[..., 2]
    m = _ramp(h, HUE[0] - 0.02, HUE[0]) * (1.0 - _ramp(h, HUE[1], HUE[1] + 0.02))
    m *= _ramp(s, SAT_MIN, SAT_MIN + 0.12) * _ramp(v, VAL_MIN, VAL_MIN + 0.12)
    return m


def warm_albedo(rgb, m):
    hsv = np.asarray(Image.fromarray(rgb).convert("HSV")).astype(np.float32)
    hsv[..., 1] = np.clip(hsv[..., 1] * (1.0 + (SAT_GAIN - 1.0) * m), 0, 255)
    hsv[..., 2] = np.clip(hsv[..., 2] * (1.0 + (ALBEDO_GAIN - 1.0) * m), 0, 255)
    return np.asarray(Image.fromarray(hsv.astype(np.uint8), "HSV").convert("RGB"))


def warm_mr(mr, m):
    out = mr.astype(np.float32)
    out[..., 1] = out[..., 1] + (ROUGH * 255.0 - out[..., 1]) * m
    out[..., 2] = out[..., 2] + (METAL * 255.0 - out[..., 2]) * m
    return np.clip(out, 0, 255).astype(np.uint8)


def _encode(arr, mime):
    b = io.BytesIO()
    if mime == "image/png":
        Image.fromarray(arr).save(b, "PNG", optimize=True)
    else:
        Image.fromarray(arr).save(b, "JPEG", quality=92)
    return b.getvalue()


def main(path, names):
    with open(path, "rb") as f:
        data = f.read()
    jlen = struct.unpack_from("<I", data, 12)[0]
    j = json.loads(data[20:20 + jlen])
    bin_off = 20 + jlen
    blen = struct.unpack_from("<I", data, bin_off)[0]
    blob = data[bin_off + 8:bin_off + 8 + blen]
    views = [bytes(blob[v.get("byteOffset", 0):v.get("byteOffset", 0) + v["byteLength"]]) for v in j["bufferViews"]]

    def image(ti):
        im = j["images"][j["textures"][ti]["source"]]
        return im, im["bufferView"]

    mats = j.get("materials", [])
    done = 0
    for mat in mats:
        nm = mat.get("name", "")
        if len(mats) > 1 and not any(nm == "Rodin_" + n for n in names):
            continue
        if mat.get("extras", {}).get(MARK):
            print(f"{path}: {nm} już poprawiony")
            continue
        pbr = mat.get("pbrMetallicRoughness", {})
        if "baseColorTexture" not in pbr or "metallicRoughnessTexture" not in pbr:
            continue
        aim, av = image(pbr["baseColorTexture"]["index"])
        mim, mv = image(pbr["metallicRoughnessTexture"]["index"])
        rgb = np.asarray(Image.open(io.BytesIO(views[av])).convert("RGB"))
        mr_img = Image.open(io.BytesIO(views[mv])).convert("RGB")
        m = brass_mask(rgb)
        mr = np.asarray(mr_img.resize(rgb.shape[1::-1])) if mr_img.size != rgb.shape[1::-1] else np.asarray(mr_img)
        mr = warm_mr(mr, m)
        if mr_img.size != rgb.shape[1::-1]:
            mr = np.asarray(Image.fromarray(mr).resize(mr_img.size))
        views[av] = _encode(warm_albedo(rgb, m), aim.get("mimeType", "image/jpeg"))
        views[mv] = _encode(mr, mim.get("mimeType", "image/jpeg"))
        mat.setdefault("extras", {})[MARK] = True
        print(f"{path}: {nm} mosiądz {m.mean() * 100:.0f}% tekstury")
        done += 1
    if not done:
        return
    # Nowy bufor: widoki po kolei, wyrównane do 4 bajtów.
    out = bytearray()
    for v, raw in zip(j["bufferViews"], views):
        while len(out) % 4:
            out.append(0)
        v["byteOffset"] = len(out)
        v["byteLength"] = len(raw)
        out += raw
    while len(out) % 4:
        out.append(0)
    j["buffers"][0]["byteLength"] = len(out)
    js = json.dumps(j, separators=(",", ":"), ensure_ascii=False).encode("utf-8")
    js += b" " * ((4 - len(js) % 4) % 4)
    total = 12 + 8 + len(js) + 8 + len(out)
    with open(path, "wb") as f:
        f.write(struct.pack("<III", 0x46546C67, 2, total))
        f.write(struct.pack("<II", len(js), 0x4E4F534A))
        f.write(js)
        f.write(struct.pack("<II", len(out), 0x004E4942))
        f.write(out)


if __name__ == "__main__":
    if len(sys.argv) < 3:
        sys.exit(__doc__)
    main(sys.argv[1], sys.argv[2:])
