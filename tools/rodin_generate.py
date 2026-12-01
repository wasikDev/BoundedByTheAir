#!/usr/bin/env python3
"""Generowanie wyposażenia wnętrza przez API Rodin (Hyper3D), tekst -> GLB.

Klucz tylko w zmiennej środowiskowej RODIN_API_KEY (nigdy w repozytorium).
Plan Creator wpuszcza do API tylko tier Gen-2.5-Low (0.5 kredytu / model,
sprawdzone 2026-11-30); quality_override ogranicza liczbę ścian.

Uruchom: RODIN_API_KEY=... python3 tools/rodin_generate.py [katalog] [nazwa ...]
  (domyślnie /mnt/project-files/rodin, wszystkie z PROMPTS)
  RODIN_IMAGE=zdjęcie.png: generowanie ze zdjęcia (prompt jako opis pomocniczy),
  potrzebne gdy tekst zawodzi (np. silnik gwiazdowy wychodził rzędowy).
Wynik: <katalog>/<nazwa>.glb i <nazwa>_podglad.webp; dalej tools/import_rodin_props.py.
"""
import json
import os
import sys
import time
import urllib.request
import uuid

API = "https://hyperhuman.deemos.com/api/v2"
TIER = "Gen-2.5-Low"
FACES = int(os.environ.get("RODIN_FACES", "20000"))  # wybór użytkownika 2026-11-30 (wersja C)

PROMPTS = {
    "gasnica": "WWII US aircraft CO2 fire extinguisher, red painted steel cylinder standing upright with brass "
               "valve on top, black trigger lever, short black hose with discharge horn, two steel mounting clamps "
               "on a small olive drab wall bracket at the back, single object",
    "butla_g1": "WWII B-17 bomber type G-1 low pressure oxygen cylinder standing upright, yellow painted steel "
                "bottle with rounded ends, brass valve fitting on top, two steel band clamps, single object",
    "butla_a4": "WWII USAAF type A-4 walk-around oxygen bottle standing upright, small yellow cylinder with black "
                "pressure regulator and small round gauge on top, canvas carrying strap, single object",
    "skrzynka_amunicji": "WWII B-17 tail gun .50 caliber ammunition box, olive drab painted sheet metal box with "
                         "hinged lid, latch, carrying handle, small feed chute opening on one side, worn paint, "
                         "single object",
    "apteczka": "WWII USAAF aeronautic first aid kit, flat rectangular olive drab canvas covered metal case "
                "standing upright, white circle with red cross on the front, two snap fasteners, single object",
    "spadochron": "WWII USAAF QAC chest parachute pack, rectangular olive drab canvas pack with webbing straps, "
                  "two metal D-ring snap hooks, red ripcord handle on the front, single object",
    "regulator_a12": "WWII USAAF type A-12 demand oxygen regulator, olive drab rectangular metal box mounted on a "
                     "flat back plate, round pressure gauge and round flow indicator blinker on the front, red emergency "
                     "lever, corrugated green rubber hose hanging down from the bottom, single object",
    "stolek_mechanika": "WWII bomber flight engineer swivel stool, round padded olive drab canvas cushion on a steel "
                        "post, three splayed steel legs with rubber feet, small circular foot ring, single object",
    "maska_a14": "WWII USAAF A-14 demand oxygen mask, half face mask covering only nose and mouth, no eye "
                 "openings, smooth green rubber, short corrugated green hose hanging down from the chin, thin "
                 "head straps with metal buckles, single object",
    "helm_m4": "WWII USAAF M4 flak helmet worn by bomber crews, low rounded olive drab steel bowl built from "
               "overlapping riveted steel plates, short hinged steel ear guards covered in olive drab cloth on both "
               "sides, leather chin strap, no brim, single object",
    "kamizelka_m1": "WWII USAAF M1 flak vest, olive drab canvas body armor with quick release red pull tab and "
                    "webbing straps, lying flat, single object",
    "skrzynka_burtowa": "WWII B-17 waist gunner .50 caliber ammunition box, tall olive drab sheet metal box mounted "
                        "on the fuselage wall, flexible ammunition feed chute coming out of the top, latches, worn "
                        "paint, single object",
    "helm_m3": "WWII USAAF M3 flak helmet, standard US M1 style round steel helmet with short brim, olive drab "
               "matte paint, two hinged steel ear flaps on the sides, khaki canvas chin strap, single object",
    "helm_m4_material": "WWII USAAF M4A2 flak helmet, low rounded dome completely covered with olive drab cloth "
                        "fabric with stitched seams, hinged ear guards covered with brown leather on both sides, "
                        "leather chin strap, no brim, single object",
    "oktant_a10": "WWII USAAF A-10A bubble octant, compact boxy black crackle finish metal housing about 25 cm "
                  "long, small eyepiece on the side, prism window on top, small round averaging clock dial, pistol "
                  "grip handle underneath, no telescope tube, single object",
    "miernik_bc221": "WWII US Army BC-221 frequency meter, wooden box with hinged lid open, black front panel "
                     "with large calibrated tuning dial and knobs, single object",
    "mae_west": "WWII USAAF B-4 Mae West inflatable life preserver vest, bright yellow rubberized fabric, deflated, "
                "with webbing straps and CO2 inflation cartridges, hanging, single object",
    "termos": "WWII US military large thermos food jug, olive drab painted metal insulated jug with screw lid "
              "and carrying handle, single object",
    "pistolet_an_m8": "WWII US AN-M8 flare pistol, single shot break action signal pistol, short fat smooth bore "
                      "barrel about 23 cm long and 4 cm wide, black painted steel frame, plain dark grip, no "
                      "revolver cylinder, single object",
    "siekiera": "WWII aircraft crash axe, single bit hatchet with one flat steel blade and a short pick spike on "
                "the back, blade painted red, short straight wooden handle wrapped with black rubber insulation, "
                "single object",
    "torba_b4": "WWII USAAF B-4 flyer's bag, olive drab canvas garment bag folded in half with leather handles, "
                "brass zippers and side pockets, single object",
    "skrzynka_rac": "WWII US signal flare cartridge box, small olive drab metal case with hinged lid open, row of "
                    "short fat red and green paper flare cartridges with brass bases inside, single object",
    "luski_50": "small pile of spent WWII .50 caliber brass machine gun cartridge cases and a few loose steel "
                "ammunition belt links lying on the floor, single object",
    "lampa_aldis": "WWII US aircraft Aldis signal lamp, black metal handheld lamp with pistol grip trigger, round "
                   "front lens with colored filter, sighting tube on top, coiled cable, single object",
    "teczka_nawigatora": "WWII USAAF navigator's map case, flat brown leather briefcase with flap, buckles and "
                         "handle, rolled maps sticking out of the top, single object",
    "racje_k": "WWII US Army K-ration box, small rectangular waxed cardboard box with printed olive and black "
               "label, single object",
    "kurtka_a2": "WWII USAAF A-2 leather flight jacket hanging on a metal wall hook, brown horsehide leather, "
                 "knit wool cuffs and waistband, shirt collar, two patch pockets with flaps, single object",
    "gogle_b8": "WWII USAAF B-8 flying goggles, rubber frame with two tinted lenses, elastic olive head strap, "
                "hanging on a small hook, single object",
    "skrzynka_narzedzi": "WWII US Army Air Forces mechanic's tool box, olive drab painted steel box with cantilever "
                         "trays opened showing wrenches and screwdrivers, handle on top, single object",
    "lufa_zapasowa": "WWII spare .50 caliber Browning M2 machine gun barrel in an olive drab canvas carrying "
                     "case with leather straps, barrel end with perforated cooling jacket sticking out, single object",
    "rekawice": "pair of WWII USAAF A-11 brown leather flight gauntlets lying on top of each other, fleece lined "
                "cuffs, single object",
    "silnik_r1820": "Wright R-1820-97 Cyclone 9 cylinder air cooled radial aircraft engine from a B-17 bomber, "
                    "uncowled, highly detailed: nine finned steel cylinders with black painted cylinder heads, "
                    "pushrod tubes, curved exhaust collector ring and stacks, ignition harness wires to each "
                    "spark plug, magnetos, propeller reduction gear nose case with propeller shaft, intake pipes, "
                    "oil lines, engine mount tube frame at the back, single object",
    "odbiornik_bc348": "WWII US BC-348 aircraft radio receiver, black wrinkle finish metal box, large tuning dial "
                       "window, several black knobs and toggle switches, chrome handles on the front panel, "
                       "single object",
    "nadajnik_bc375": "WWII US BC-375 aircraft radio transmitter, black wrinkle finish metal cabinet, front panel "
                      "with large tuning knobs, round meters and a tuning unit drawer, single object",
    "tasma_50": "WWII .50 caliber Browning machine gun ammunition belt, short coiled length of linked brass "
                "cartridges with silver steel links, lying loosely curved, single object",
    "wiadro_lusek": "WWII bomber gunner's olive drab canvas spent shell case bag hanging under a machine gun, open "
                    "top filled with brass .50 caliber shell casings, metal frame rim, single object",
    "teczka_map": "WWII USAAF navigator's flat map case, olive drab canvas folder with leather corners and strap, "
                  "folded aeronautical charts sticking out, single object",
    "radiokompas": "WWII US Army Air Forces BC-433 radio compass receiver, black wrinkle finish metal box with "
                   "front panel, round tuning dial, knobs and switches, mounting rack with shock absorbers, single object",
}


def call(path, key, fields=None, payload=None, image=None):
    if fields is not None:  # multipart/form-data
        b = uuid.uuid4().hex
        body = b"".join(
            f'--{b}\r\nContent-Disposition: form-data; name="{k}"\r\n\r\n{v}\r\n'.encode() for k, v in fields.items()
        )
        if image:  # zdjęcie wzorcowe (zdjęcie -> 3D), pole "images"
            ext = os.path.splitext(image)[1].lstrip(".").lower() or "png"
            with open(image, "rb") as fh:
                body += (f'--{b}\r\nContent-Disposition: form-data; name="images"; filename="ref.{ext}"\r\n'
                         f"Content-Type: image/{'jpeg' if ext == 'jpg' else ext}\r\n\r\n").encode() + fh.read() + b"\r\n"
        body += f"--{b}--\r\n".encode()
        ctype = f"multipart/form-data; boundary={b}"
    else:
        body, ctype = json.dumps(payload).encode(), "application/json"
    req = urllib.request.Request(API + path, data=body, method="POST",
                                 headers={"Authorization": "Bearer " + key, "Content-Type": ctype})
    with urllib.request.urlopen(req, timeout=60) as r:
        return json.load(r)


def main():
    key = os.environ.get("RODIN_API_KEY")
    if not key:
        raise SystemExit("brak RODIN_API_KEY")
    out = sys.argv[1] if len(sys.argv) > 1 else "/mnt/project-files/rodin"
    names = sys.argv[2:] or list(PROMPTS)
    os.makedirs(out, exist_ok=True)
    jobs = {}
    for name in names:
        r = call("/rodin", key, fields=dict(prompt=PROMPTS[name], tier=TIER, geometry_file_format="glb",
                                           material="PBR", mesh_mode="Raw", quality_override=FACES),
                 image=os.environ.get("RODIN_IMAGE"))
        if "uuid" not in r:
            raise SystemExit(f"{name}: {r}")
        jobs[name] = r
        print(f"{name}: wysłane ({r.get('consumed')} kr.)", flush=True)
    pending = dict(jobs)
    while pending:
        time.sleep(15)
        for name, r in list(pending.items()):
            st = call("/status", key, payload={"subscription_key": r["jobs"]["subscription_key"]})
            states = [j["status"] for j in st.get("jobs", [])]
            if any(s == "Failed" for s in states):
                print(f"{name}: BŁĄD {states}", flush=True)
                del pending[name]
            elif states and all(s == "Done" for s in states):
                files = call("/download", key, payload={"task_uuid": r["uuid"]})["list"]
                for f in files:
                    if f["name"].endswith(".glb"):
                        urllib.request.urlretrieve(f["url"], os.path.join(out, name + ".glb"))
                    elif f["name"].endswith(".webp"):
                        urllib.request.urlretrieve(f["url"], os.path.join(out, name + "_podglad.webp"))
                print(f"{name}: pobrane", flush=True)
                del pending[name]


if __name__ == "__main__":
    main()
