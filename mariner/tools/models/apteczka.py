# Apteczka samolotowa „Kit, First Aid, Aeronautic”: obraz otwartego zestawu (kartka w grze) i model zamkniętego (wieszak, ramię).
#   python3 apteczka.py [KATALOG_ROBOCZY] [próbki]     (pip: bpy 5.3, pillow; apt: fonts-bebas-neue)
# Wynik w game/assets/apteczka: APTECZKA_pelna.jpg i APTECZKA_pusta.jpg (ten sam kadr; gra wycina z pełnej tylko to, co zostało),
# APTECZKA_ZAMKNIETA.glb. Wycinki rzeczy (KOMORKI) są przepisane w Gra/KartkaApteczki.cs.
# Źródła: med-dept.com (skład z 1944), opisy aukcyjne IMA: płócienna torba oliwkowa, zamek z trzech stron, czerwony krzyż z lewej, napis z prawej,
# cztery zatrzaski lift-the-dot. Zgadnięte: wymiary (28 × 20 × 9 cm), układ przegród, dokładny wygląd i treść etykiet.
import math, os, random, sys
import bpy
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROB = sys.argv[1] if len(sys.argv) > 1 else "/tmp/apt"
PROBKI = int(sys.argv[2]) if len(sys.argv) > 2 else 96
WY = os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../game/assets/apteczka")
os.makedirs(WY, exist_ok=True); os.makedirs(ROB, exist_ok=True)
SZER, WYS, PX = 60.0, 37.0, 24          # kadr w cm i piksele na cm
# rzecz: (x0, y0, x1, y1) w cm od środka kadru, y w górę
KOMORKI = {
    "duzy": (-28, 0.6, -14.8, 15.8), "maly": (-14.4, 0.6, -1.6, 15.8), "opaska": (-28, -15.8, -14.8, -0.2), "plaster": (-14.4, -15.8, -1.6, -0.2),
    "morfina": (1.6, 0.6, 10.2, 15.8), "sulfanilamid": (10.4, 0.6, 19, 15.8), "sulfadiazyna": (19.2, 0.6, 28, 15.8),
    "masc": (1.6, -15.8, 14.4, -0.2), "amoniak": (14.8, -15.8, 28, -0.2),
}
KIESZEN = 3.6                            # wysokość płóciennej kieszeni u dołu każdej przegrody
OLIW, OLIW2, TASMA = (0.115, 0.108, 0.052), (0.090, 0.086, 0.043), (0.17, 0.155, 0.085)


def font(n):
    for p in ("/usr/share/fonts/opentype/bebas-neue/BebasNeue-Bold.otf", "/usr/share/fonts/truetype/dejavu/DejaVuSansCondensed-Bold.ttf"):
        if os.path.exists(p): return ImageFont.truetype(p, n)
    raise SystemExit("brak fontu: apt install fonts-bebas-neue")


def etykieta(nazwa, w, h, tlo, tusz, linie, ramka=False, krzyz=None, pas=None):
    """Druk na kartoniku: linie = (tekst, wysokość liter jako część h, y środka jako część h). Lekko wytarty i nierówno odbity."""
    S = 70; W, H = int(w * S), int(h * S)
    im = Image.new("RGB", (W, H), tlo); d = ImageDraw.Draw(im)
    if pas: d.rectangle([0, int(pas[0] * H), W, int(pas[1] * H)], fill=pas[2])
    if ramka: d.rectangle([W * .035, H * .05, W * .965, H * .95], outline=tusz, width=max(3, W // 160))
    for t, r, y in linie:
        kol = tusz
        if t.startswith("!"): t, kol = t[1:], tlo if pas else (140, 26, 20)
        n = int(r * H)
        while font(n).getlength(t) > W * .86: n -= 1
        d.text((W / 2, y * H), t, font=font(n), fill=kol, anchor="mm")
    if krzyz: cx, cy, r = krzyz[0] * W, krzyz[1] * H, krzyz[2] * H; [d.rectangle(q, fill=(150, 24, 20)) for q in ([cx - r, cy - r / 3, cx + r, cy + r / 3], [cx - r / 3, cy - r, cx + r / 3, cy + r])]
    random.seed(nazwa)
    m = Image.effect_noise((W // 6 + 1, H // 6 + 1), 60).resize((W, H), Image.BICUBIC).point(lambda v: max(0, min(90, (v - 150) * 2)))
    im.paste(Image.new("RGB", (W, H), tlo), (0, 0), m)
    b = Image.new("L", (W, H), 0); ImageDraw.Draw(b).rectangle([0, 0, W - 1, H - 1], outline=150, width=9)
    im.paste(Image.new("RGB", (W, H), tuple(min(255, int(c * 1.25 + 14)) for c in tlo)), (0, 0), b.filter(ImageFilter.GaussianBlur(5)))
    p = os.path.join(ROB, f"et_{nazwa}.png"); im.save(p); return p


# ---------------- materiały ----------------
def mat(nazwa, kolor, szorst=.8, metal=0., obraz=None, plotno=0., szum=.15, wybrzusz=.0):
    m = bpy.data.materials.new(nazwa); m.use_nodes = True; N, L = m.node_tree.nodes, m.node_tree.links
    b = N["Principled BSDF"]; b.inputs["Roughness"].default_value = szorst; b.inputs["Metallic"].default_value = metal
    wsp = N.new("ShaderNodeTexCoord")
    if obraz:
        t = N.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(obraz); zrodlo = t.outputs["Color"]
    else:
        t = N.new("ShaderNodeRGB"); t.outputs[0].default_value = (*kolor, 1); zrodlo = t.outputs[0]
    n = N.new("ShaderNodeTexNoise"); n.inputs["Scale"].default_value = .55; n.inputs["Detail"].default_value = 9; L.new(wsp.outputs["Object"], n.inputs["Vector"])
    r = N.new("ShaderNodeMapRange"); r.inputs["To Min"].default_value = 1 - szum * 1.6; r.inputs["To Max"].default_value = 1 + szum * 1.6; L.new(n.outputs["Fac"], r.inputs["Value"])
    x = N.new("ShaderNodeVectorMath"); x.operation = "SCALE"; L.new(zrodlo, x.inputs[0]); L.new(r.outputs[0], x.inputs["Scale"]); L.new(x.outputs[0], b.inputs["Base Color"])
    wys = None
    if plotno:
        fale = []
        for k in "XY":
            f = N.new("ShaderNodeTexWave"); f.bands_direction = k; f.inputs["Scale"].default_value = 2.6; f.inputs["Distortion"].default_value = .7; f.inputs["Detail Scale"].default_value = 3
            L.new(wsp.outputs["Object"], f.inputs["Vector"]); fale.append(f)
        s = N.new("ShaderNodeMath"); s.operation = "MAXIMUM"; L.new(fale[0].outputs["Fac"], s.inputs[0]); L.new(fale[1].outputs["Fac"], s.inputs[1]); wys = s.outputs[0]; sila = plotno
    elif wybrzusz:
        f = N.new("ShaderNodeTexNoise"); f.inputs["Scale"].default_value = 1.1; f.inputs["Detail"].default_value = 6; L.new(wsp.outputs["Object"], f.inputs["Vector"]); wys = f.outputs["Fac"]; sila = wybrzusz
    if wys:
        u = N.new("ShaderNodeBump"); u.inputs["Strength"].default_value = sila; u.inputs["Distance"].default_value = .06 if plotno else .25; L.new(wys, u.inputs["Height"]); L.new(u.outputs[0], b.inputs["Normal"])
    return m


def obiekt(nazwa, me, m, poz=(0, 0, 0), obr=(0, 0, 0), kol=None):
    o = bpy.data.objects.new(nazwa, me); o.location = poz; o.rotation_euler = obr
    for q in (m if isinstance(m, (list, tuple)) else [m]): me.materials.append(q)
    (kol or bpy.context.scene.collection).objects.link(o); return o


def klocek(nazwa, w, h, g, m, poz, kat=0, wierzch=None, faza=.12, kol=None, pogniec=0.):
    """Pudełko w × h × g (cm), spód na poz.z; wierzch = materiał z drukiem na całej górnej ścianie."""
    import bmesh
    b = bmesh.new(); bmesh.ops.create_cube(b, size=1); bmesh.ops.scale(b, vec=(w, h, g), verts=b.verts)
    uv = b.loops.layers.uv.new()
    for f in b.faces:
        f.material_index = 1 if wierzch and f.normal.z > .5 else 0
        for l in f.loops: l[uv].uv = (l.vert.co.x / w + .5, l.vert.co.y / h + .5)
    me = bpy.data.meshes.new(nazwa); b.to_mesh(me); b.free()
    o = obiekt(nazwa, me, [m] + ([wierzch] if wierzch else []), (poz[0], poz[1], poz[2] + g / 2), (0, 0, math.radians(kat)), kol)
    if pogniec:
        s = o.modifiers.new("s", "SUBSURF"); s.subdivision_type = "SIMPLE"; s.levels = s.render_levels = 5
        t = bpy.data.textures.new(nazwa, "CLOUDS"); t.noise_scale = 2.4
        d = o.modifiers.new("d", "DISPLACE"); d.texture = t; d.strength = pogniec; d.texture_coords = "GLOBAL"
    f = o.modifiers.new("f", "BEVEL"); f.width = faza; f.segments = 3; f.limit_method = "ANGLE"
    if not pogniec: o.modifiers.move(0, 0)
    for p in me.polygons: p.use_smooth = True
    return o


def walec(nazwa, r, dl, m, poz, obr, kol=None, r2=None):
    import bmesh
    b = bmesh.new(); bmesh.ops.create_cone(b, cap_ends=True, segments=32, radius1=r, radius2=r if r2 is None else r2, depth=dl)
    me = bpy.data.meshes.new(nazwa); b.to_mesh(me); b.free()
    for p in me.polygons: p.use_smooth = len(p.vertices) == 4
    return obiekt(nazwa, me, m, poz, obr, kol)


def rzeczy(K):
    karton, papier = mat("karton", (.30, .25, .15), .85, wybrzusz=.15), mat("papier", (.55, .50, .38), .8, wybrzusz=.25)
    def druk(n, *a, **k): return mat("d_" + n, (1, 1, 1), .72, obraz=etykieta(n, *a, **k), szum=.10, wybrzusz=.12)
    oliwE, czarny, krem = (104, 98, 62), (24, 22, 16), (205, 190, 150)
    # duże opatrunki: dwa zawinięte pakiety, jeden na drugim
    d = druk("duzy", 11.2, 11, oliwE, czarny, [("LARGE", .11, .13), ("FIRST-AID DRESSING", .12, .27), ("CARLISLE MODEL", .065, .39), ("STERILIZED", .06, .50), ("!RED COLOR INDICATES", .055, .63), ("!BACK OF DRESSING", .055, .70), ("PUT OTHER SIDE NEXT TO WOUND", .055, .81), ("ONE DRESSING", .05, .90)])
    ob = mat("owijka", (.135, .122, .060), .8, wybrzusz=.5)
    klocek("duzy1", 11.2, 11, 2.6, ob, (-21.1, 8.0, .5), 1.5, d, .5, K, .25); klocek("duzy2", 11.2, 11, 2.4, ob, (-21.6, 8.9, 3.0), -3.5, d, .5, K, .25)
    d = druk("maly", 9.4, 7, krem, czarny, [("SMALL", .13, .16), ("FIRST-AID DRESSING", .15, .34), ("STERILE", .09, .52), ("FOR MEDIUM SIZED WOUNDS", .075, .68), ("TEAR HERE TO OPEN", .07, .84)], ramka=True)
    klocek("maly1", 9.4, 7, 2.1, karton, (-8.2, 10.4, .5), -2, d, .14, K); klocek("maly2", 9.4, 7, 2.1, karton, (-7.8, 6.4, .7), 2.5, d, .14, K)
    # opaska uciskowa: zwinięta taśma z klamrą
    tas = mat("tasma_op", (.33, .29, .17), .9, plotno=.6); alu = mat("alu", (.62, .62, .60), .35, 1., szum=.1)
    import bmesh
    b = bmesh.new(); popr = None; n = 520; obrot = 9.5
    for i in range(n):
        f = i / n; a = f * obrot * math.tau; r = .55 + f * 3.6 + .05 * math.sin(3 * a); x, y = r * math.cos(a) * 1.12, r * math.sin(a)
        p = [b.verts.new((x, y, z)) for z in (0, 2.6)]
        if popr: b.faces.new((popr[0], p[0], p[1], popr[1]))
        popr = p
    me = bpy.data.meshes.new("tasma"); b.to_mesh(me); b.free(); o = obiekt("tasma", me, tas, (-21.2, -6.6, .5), (0, 0, 0), K)
    q = o.modifiers.new("g", "SOLIDIFY"); q.thickness = .24
    klocek("koniec", 8.6, 2.5, .22, tas, (-20.8, -12.0, 1.2), 9, None, .06, K, .1)
    for dx, dy, w, h in ((0, 1.55, 3.0, .35), (0, -1.55, 3.0, .35), (-1.35, 0, .35, 3.1), (1.35, 0, .35, 3.1), (.1, 0, .3, 3.1)): klocek("klamra", w, h, .28, alu, (-24.0 + dx, -12.4 + dy, 1.45), 0, None, .09, K)
    # plastry i jodyna
    d = druk("plaster", 9.6, 4.2, (176, 42, 34), (238, 226, 196), [("ADHESIVE BANDAGES", .24, .30), ("1 IN. x 3 IN.", .16, .58), ("16 COUNT", .15, .80)], ramka=True)
    klocek("plastry", 9.6, 4.2, 2.6, mat("blacha_cz", (.36, .05, .04), .45), (-8.1, -6.2, .5), -2, d, .2, K)
    d = druk("jodyna", 9.0, 4.0, (196, 160, 84), (60, 26, 14), [("IODINE SWABS", .27, .33), ("MILD TINCTURE  —  EXTERNAL USE", .13, .62), ("!POISON", .17, .83)], ramka=True)
    klocek("jodyna", 9.0, 4.0, 1.9, karton, (-7.9, -11.3, .6), 3, d, .12, K)
    # morfina: pudełko i dwie tubki z igłą pod osłonką
    d = druk("morfina", 6.6, 7.4, krem, czarny, [("SOLUTION OF", .055, .10), ("MORPHINE", .135, .23), ("TARTRATE", .115, .37), ("1/2 GRAIN", .09, .52), ("!WARNING: MAY BE", .06, .67), ("!HABIT FORMING", .06, .75), ("HYPODERMIC INJECTION", .05, .87)], ramka=True)
    klocek("morfina", 6.6, 7.4, 1.6, karton, (5.9, 6.3, .5), 1.5, d, .12, K)
    cyna, plast = mat("cyna", (.56, .56, .54), .42, .9, szum=.1), mat("oslonka", (.78, .72, .55), .25)
    for i, (x, kat) in enumerate(((4.5, 4), (7.2, -5))):
        a = math.radians(kat); y = 12.1
        o = klocek(f"tubka{i}", 1.35, 3.2, .8, cyna, (x, y - 1.3, 2.15), kat, None, .3, K); klocek(f"zagiecie{i}", 1.6, .45, .3, cyna, (x + 2.9 * -math.sin(-a) * -1 * 0, y - 3.0, 2.3), kat, None, .08, K)
        walec(f"szyjka{i}", .36, .5, cyna, (x, y + .5, 2.5), (math.radians(90), 0, a), K); walec(f"igla{i}", .27, 2.1, plast, (x - math.sin(a) * 1.6, y + 1.8, 2.5), (math.radians(90), 0, a), K)
    # sulfanilamid: koperta
    d = druk("sulfanilamid", 7.0, 9.4, (214, 202, 168), (30, 40, 70), [("STERILE", .06, .12), ("CRYSTALLINE", .075, .23), ("SULFANILAMIDE", .10, .35), ("5 GRAMS", .085, .48), ("SPRINKLE ON WOUND", .06, .63), ("BEFORE DRESSING", .06, .71), ("!TEAR HERE", .055, .88)], ramka=True)
    klocek("koperta", 7.0, 9.4, .9, papier, (14.7, 7.2, .5), -3, d, .3, K, .35)
    # sulfadiazyna
    d = druk("sulfadiazyna", 6.6, 5.2, (232, 224, 200), czarny, [("8 TABLETS", .12, .17), ("SULFADIAZINE", .19, .38), ("0.5 GRAM EACH", .11, .58), ("TAKE WITH PLENTY OF WATER", .085, .80)], pas=(.68, .92, (190, 60, 40)))
    d2 = druk("sulfadiazyna2", 6.6, 5.2, (232, 224, 200), czarny, [("8 TABLETS", .12, .17), ("SULFADIAZINE", .19, .38), ("0.5 GRAM EACH", .11, .58), ("TAKE WITH PLENTY OF WATER", .085, .80)], ramka=True)
    klocek("tabletki", 6.6, 5.2, 1.9, karton, (23.6, 5.7, .5), 4, d2, .12, K)
    biel = mat("tabletka", (.86, .84, .78), .6)
    for x, y in ((21.6, 10.4), (23.2, 10.9), (24.9, 10.3)): walec("tabl", .62, .36, biel, (x, y, .75), (0, 0, 0), K)
    # maść na oparzenia: tuba w poprzek pudełka
    d = druk("masc", 10.6, 6.4, krem, (120, 26, 20), [("BURN INJURY SET", .17, .20), ("BORIC ACID OINTMENT", .115, .42), ("SPREAD THINLY OVER BURNED AREA", .075, .62), ("DO NOT BREAK BLISTERS", .075, .76)], ramka=True)
    klocek("masc", 10.6, 6.4, 1.8, karton, (8.0, -10.0, .5), 1, d, .12, K)
    d = druk("tuba", 7.4, 2.7, (222, 214, 190), (120, 26, 20), [("OINTMENT", .34, .33), ("FOR BURNS  3/4 OZ.", .22, .70)])
    klocek("tuba", 7.4, 2.7, 1.3, cyna, (7.4, -4.0, .6), -6, d, .45, K); walec("nakretka", .75, 1.3, mat("bakelit", (.03, .025, .02), .35), (11.7, -4.45, 1.3), (0, math.radians(90), math.radians(-6)), K)
    # amoniak: pudełko i ampułki w oplocie
    d = druk("amoniak", 8.0, 5.8, (206, 214, 206), (24, 44, 34), [("AROMATIC", .11, .16), ("AMMONIA", .21, .36), ("FOR FAINTING", .105, .58), ("CRUSH AND HOLD NEAR NOSE", .085, .78)], ramka=True)
    klocek("amoniak", 8.0, 5.8, 1.9, karton, (21.2, -10.4, .5), -2, d, .12, K)
    opl = mat("oplot", (.74, .72, .64), .95, plotno=.8)
    for i in range(4):
        x = 17.7 + i * 2.3; walec("amp", .52, 3.5, opl, (x, -4.2 + .25 * (i % 2), 1.1), (math.radians(90), 0, math.radians((-5, 3, -2, 6)[i])), K)


def torba():
    pl, pl2, tasma = mat("plotno", OLIW, .92, plotno=.55, szum=.22), mat("plotno2", OLIW2, .92, plotno=.55, szum=.2), mat("tasma", TASMA, .9, plotno=.7)
    nit, mos = mat("nic", (.30, .27, .16), .9), mat("mosiadz", (.50, .37, .16), .38, 1.)
    for zn in (-1, 1): klocek("polowa", 28.2, 33.4, .5, pl, (zn * 14.9, 0, -.1), 0, None, .2, None, .35)
    klocek("grzbiet", 2.2, 33.2, .5, tasma, (0, 0, .15), 0, None, .2, None, .15)
    for zn in (-1, 1):     # taśma zamka i ząbki z trzech stron
        klocek("lam", 1.3, 34.4, .55, tasma, (zn * 28.7, 0, 0), 0, None, .2, None, .12)
        for y in (-1, 1): klocek("lam", 28.4, 1.3, .55, tasma, (zn * 14.9, y * 16.8, 0), 0, None, .2, None, .12)
        i = 0
        while i * .42 < 33.4: klocek("zab", .55, .2, .28, mos, (zn * 29.4, -16.7 + i * .42, .3), 0, None, .04); i += 1
        for y in (-1, 1):
            for j in range(int(27 / .42)): klocek("zab", .2, .55, .28, mos, (zn * (1.8 + j * .42), y * 17.5, .3), 0, None, .04)
    for x0, y0, x1, y1 in KOMORKI.values():   # kieszeń u dołu przegrody, przeszyta
        w, cx = x1 - x0 - .5, (x0 + x1) / 2
        yield klocek("kieszen", w, KIESZEN, .32, pl2, (cx, y0 + KIESZEN / 2 + .2, .35), 0, None, .14, None, .22), (cx, y0, w)
        yield klocek("rant", w, .7, .4, tasma, (cx, y0 + KIESZEN - .1, .45), 0, None, .12, None, .12), None
        for zn in (-1, 1):
            for j in range(7): klocek("scieg", .09, .3, .08, nit, (cx + zn * (w / 2 - .22), y0 + .5 + j * .45, .78), 0, None, .02)
    klocek("przegroda", .7, 30, .5, tasma, (-14.6, 0, .3), 0, None, .15, None, .1)


def scena():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    s = bpy.context.scene; s.render.engine = "CYCLES"; s.cycles.samples = PROBKI; s.cycles.use_denoising = True; s.cycles.max_bounces = 4
    s.render.resolution_x, s.render.resolution_y = int(SZER * PX), int(WYS * PX); s.view_settings.view_transform = "AgX"; s.render.image_settings.file_format = "PNG"
    w = bpy.data.worlds.new("w"); w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (.75, .85, 1, 1); w.node_tree.nodes["Background"].inputs[1].default_value = .45; s.world = w
    k = bpy.data.objects.new("kam", bpy.data.cameras.new("kam")); k.data.type = "ORTHO"; k.data.ortho_scale = SZER; k.location = (0, 0, 60); s.collection.objects.link(k); s.camera = k
    for poz, moc, rozm, kol in (((-45, 40, 55), 52000, 22, (1, .93, .80)), ((50, -10, 40), 9000, 40, (.8, .9, 1))):
        l = bpy.data.lights.new("l", "AREA"); l.energy = moc; l.size = rozm; l.color = kol
        o = bpy.data.objects.new("l", l); o.location = poz; s.collection.objects.link(o)
        c = o.constraints.new("TRACK_TO"); c.target = k; e = bpy.data.objects.new("cel", None); s.collection.objects.link(e); c.target = e; c.track_axis = "TRACK_NEGATIVE_Z"; c.up_axis = "UP_Y"
    klocek("koc", 90, 70, .4, mat("koc", (.055, .062, .058), .95, plotno=.8, szum=.3), (0, 0, -1.2), 0, None, .1)
    return s


def otwarta():
    s = scena(); kies = list(torba())
    K = bpy.data.collections.new("rzeczy"); s.collection.children.link(K); rzeczy(K)
    for plik, ukryj in (("pelna", False), ("pusta", True)):
        K.hide_render = ukryj; s.render.filepath = os.path.join(ROB, plik + ".png")
        for (o, gdzie), (rant, _) in zip(kies[::2], kies[1::2]):     # pełna kieszeń wybrzusza się nad rzeczami, pusta leży płasko
            g = 0 if ukryj else 5.0 if gdzie[0] < -20 and gdzie[1] > 0 else 2.3
            o.location.z, rant.location.z = .51 + g, .65 + g
        bpy.ops.render.render(write_still=True)
        Image.open(s.render.filepath).convert("RGB").save(os.path.join(WY, f"APTECZKA_{plik}.jpg"), quality=90)


def zamknieta():
    """Zamknięty zestaw 28 × 20 × 9 cm (metry, przód = +Z, spód y = 0) z teksturą narysowaną w PIL."""
    import bmesh
    n = 1024; r = random.Random(3)
    im = Image.new("RGB", (n, n), (74, 70, 44))
    sz = Image.effect_noise((n, n), 18).point(lambda v: v * 2 // 3); im = Image.blend(im, Image.merge("RGB", (sz, sz, sz)), .08)
    pl = Image.effect_noise((n // 32, n // 32), 60).resize((n, n), Image.BICUBIC); im = Image.blend(im, Image.merge("RGB", (pl, pl, pl)).point(lambda v: v * 2 // 3), .08)
    d = ImageDraw.Draw(im)
    for i in range(0, n, 4): d.line([(i, 0), (i, n)], fill=tuple(int(c * .9) for c in (92, 88, 58))) if i % 8 == 0 else None
    H = int(n * 20 / 28)     # przód: u 0–1, v 0–20/28 (dół obrazu = pas na boki)
    cx, cy, a = int(n * .24), H // 2, int(n * .105)
    for q in ([cx - a, cy - a // 3, cx + a, cy + a // 3], [cx - a // 3, cy - a, cx + a // 3, cy + a]): d.rectangle(q, fill=(138, 30, 24))
    for t, y, w in (("KIT, FIRST AID", .36, 62), ("AERONAUTIC", .50, 62), ("U. S.", .64, 54)): d.text((n * .66, H * y), t, font=font(w), fill=(26, 25, 18), anchor="mm")
    for y in (int(H * .055), int(H * .945)): [d.line([(x, y), (x + 9, y)], fill=(150, 142, 98), width=2) for x in range(30, n - 30, 17)]
    y0 = H + 20; d.rectangle([0, y0, n, y0 + 90], fill=(118, 110, 74))
    for x in range(0, n, 8): d.rectangle([x, y0 + 38, x + 4, y0 + 52], fill=(172, 140, 76))      # zamek na bokach
    ziarno = Image.effect_noise((n, n), 40).point(lambda v: max(0, v - 175)); im.paste(Image.new("RGB", (n, n), (104, 98, 66)), (0, 0), ziarno)
    tex = os.path.join(ROB, "APTECZKA_plotno.png"); im.save(tex)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    w, h, g = .28, .20, .09; b = bmesh.new(); uv = b.loops.layers.uv.new(); X, Y = 14, 10
    def pkt(i, j, zn):      # poduszka: środek wypchnięty, brzegi cieńsze, lekko pofałdowana
        x, y = i / X, j / Y; wyp = (math.sin(math.pi * min(max(x, .02), .98)) ** .35) * (math.sin(math.pi * min(max(y, .02), .98)) ** .35)
        return ((x - .5) * w, y * h, zn * (g / 2 * (.55 + .45 * wyp) + .0016 * math.sin(9 * x + 5 * y + zn)))
    for zn in (1, -1):
        V = [[b.verts.new(pkt(i, j, zn)) for j in range(Y + 1)] for i in range(X + 1)]
        for i in range(X):
            for j in range(Y):
                k = [(i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)]; k = k if zn > 0 else k[::-1]
                f = b.faces.new([V[p][q] for p, q in k])
                for l, (p, q) in zip(f.loops, k): l[uv].uv = (p / X, 1 - (1 - q / Y) * H / n) if zn > 0 else (.02 + .06 * p / X, .92 + .06 * q / Y)
        if zn > 0: V0 = V
    ob = [(i, 0) for i in range(X)] + [(X, j) for j in range(Y)] + [(i, Y) for i in range(X, 0, -1)] + [(0, j) for j in range(Y, 0, -1)]
    for t, (p, q) in enumerate(zip(ob, ob[1:] + ob[:1])):
        f = b.faces.new([V0[q[0]][q[1]], V0[p[0]][p[1]], V[p[0]][p[1]], V[q[0]][q[1]]])
        for l, (u, v) in zip(f.loops, ((t + 1, 0), (t, 0), (t, 1), (t + 1, 1))): l[uv].uv = (u / 12 % 4, 1 - (y0 + 90 * v) / n)
    # uchwyt z taśmy u góry i cztery zatrzaski
    def pas(pts, sz):
        pop = None
        for x, y, z in pts:
            q = [b.verts.new((x, y, z + s)) for s in (-sz / 2, sz / 2)]
            if pop:
                for ks in ((pop[0], q[0], q[1], pop[1]), (pop[1], q[1], q[0], pop[0])):
                    f = b.faces.new([b.verts.new(k.co) for k in ks]); [setattr(l[uv], "uv", (.3 + .02 * i, 1 - (y0 + 10) / n)) for i, l in enumerate(f.loops)]
            pop = q
    pas([(-.07 + .14 * i / 10, h - .004 + .030 * math.sin(math.pi * i / 10) ** .6, 0) for i in range(11)], .024)
    me = bpy.data.meshes.new("APTECZKA"); b.normal_update(); b.to_mesh(me); b.free()
    for p in me.polygons: p.use_smooth = True
    m = bpy.data.materials.new("MAT_APTECZKA"); m.use_nodes = True; N = m.node_tree; t = N.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(tex)
    N.links.new(t.outputs[0], N.nodes["Principled BSDF"].inputs["Base Color"]); N.nodes["Principled BSDF"].inputs["Roughness"].default_value = .92
    o = obiekt("APTECZKA", me, m)
    o.rotation_euler = (math.radians(90), 0, 0)      # glTF: y w górę
    bpy.context.view_layer.objects.active = o; o.select_set(True); bpy.ops.object.transform_apply(rotation=True)
    bpy.ops.export_scene.gltf(filepath=os.path.join(WY, "APTECZKA_ZAMKNIETA.glb"), export_format="GLB", export_image_format="JPEG", export_jpeg_quality=88)


if __name__ == "__main__":
    if "--tylko-zamknieta" not in sys.argv: otwarta()
    zamknieta()
    for k, (x0, y0, x1, y1) in KOMORKI.items(): print(k, [round(v) for v in ((x0 + SZER / 2) * PX, (WYS / 2 - y1) * PX, (x1 - x0) * PX, (y1 - y0) * PX)])
