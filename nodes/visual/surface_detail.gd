## Drobny detal powierzchni dla gładkich, jednolitych materiałów (bez własnej
## tekstury i bez UV): plamista farba z zaciekami, szczotkowany i porysowany
## metal, splot płótna. Tekstury i mapy normalnych generowane raz na CPU
## (bezszwowe, 512 px na 0,5 m), nakładane trójplanarnie w układzie obiektu,
## więc nie pływają po poszyciu. Koszt GPU: kilka próbek tekstury więcej na
## piksel tych materiałów, bez dodatkowych przejść.
class_name SurfaceDetail
extends RefCounted

enum Kind { PAINT, METAL, FABRIC }

const SIZE: int = 512
## Powtórzenie tekstury co 0,5 m.
const UV_SCALE: float = 2.0

const METAL_WORDS: PackedStringArray = ["steel", "stal", "alum", "metal", "okuci", "brass", "mosi", "chrom",
		"iron", "barrel", "lufa", "gun", "bolt", "rivet", "nit", "bomb"]
const FABRIC_WORDS: PackedStringArray = ["canvas", "płótn", "plotn", "fabric", "quilt", "obszyc",
		"cushion", "poduszk", "strap", "pas_", "belt", "webbing", "suit", "kombinez", "piping"]

static var _albedo: Dictionary = {}
static var _normal: Dictionary = {}


static func kind_for(names: String) -> Kind:
	var low: String = names.to_lower()
	for w: String in FABRIC_WORDS:
		if low.contains(w):
			return Kind.FABRIC
	for w: String in METAL_WORDS:
		if low.contains(w):
			return Kind.METAL
	return Kind.PAINT


static func albedo(kind: Kind) -> Texture2D:
	if not _albedo.has(kind):
		_build(kind)
	return _albedo[kind]


static func normal(kind: Kind) -> Texture2D:
	if not _normal.has(kind):
		_build(kind)
	return _normal[kind]


static func is_detail_texture(t: Texture2D) -> bool:
	return t != null and (_albedo.values().has(t) or _normal.values().has(t))


static func _noise(seed_v: int, freq: float, octaves: int) -> PackedFloat32Array:
	var n: FastNoiseLite = FastNoiseLite.new()
	n.seed = seed_v
	n.noise_type = FastNoiseLite.TYPE_SIMPLEX_SMOOTH
	n.frequency = freq
	n.fractal_type = FastNoiseLite.FRACTAL_FBM
	n.fractal_octaves = octaves
	var img: Image = n.get_seamless_image(SIZE, SIZE, false, false, 0.2)
	img.convert(Image.FORMAT_L8)
	var data: PackedByteArray = img.get_data()
	var out: PackedFloat32Array = PackedFloat32Array()
	out.resize(SIZE * SIZE)
	for i: int in SIZE * SIZE:
		out[i] = float(data[i]) / 255.0
	return out


## Wysokość 0..1 i jasność (mnożnik koloru 0..1) dla danego rodzaju.
static func _build(kind: Kind) -> void:
	var h: PackedFloat32Array = PackedFloat32Array()
	var a: PackedFloat32Array = PackedFloat32Array()
	h.resize(SIZE * SIZE)
	a.resize(SIZE * SIZE)
	var rng: RandomNumberGenerator = RandomNumberGenerator.new()
	rng.seed = 1943 + int(kind)
	match kind:
		Kind.PAINT:
			# Plamy wyblaknięcia (duże), nierówny nałożony pędzlem/pistoletem
			# lakier (średnie, „skórka pomarańczy”), drobne ziarno.
			var big: PackedFloat32Array = _noise(11, 0.006, 4)
			var mid: PackedFloat32Array = _noise(12, 0.05, 3)
			var fine: PackedFloat32Array = _noise(13, 0.35, 1)
			for i: int in SIZE * SIZE:
				h[i] = mid[i] * 0.7 + fine[i] * 0.3
				a[i] = 0.84 + 0.12 * smoothstep(0.25, 0.75, big[i]) + 0.04 * (fine[i] - 0.5)
			# Zacieki pionowe (spływający olej, woda) w kierunku -V.
			for s: int in 18:
				var x0: int = rng.randi_range(0, SIZE - 1)
				var y0: int = rng.randi_range(0, SIZE - 1)
				var ln: int = rng.randi_range(40, 220)
				var w: float = rng.randf_range(1.5, 5.0)
				var k: float = rng.randf_range(0.04, 0.1)
				for dy: int in ln:
					var fade: float = 1.0 - float(dy) / float(ln)
					for dx: int in range(-6, 7):
						var f: float = exp(-float(dx * dx) / (w * w)) * fade * k
						var idx: int = posmod(y0 + dy, SIZE) * SIZE + posmod(x0 + dx, SIZE)
						a[idx] -= f
			_scratches(a, h, rng, 60, 0.05)
		Kind.METAL:
			# Szczotkowanie wzdłuż U, plamy utlenienia, rysy.
			var streak: PackedFloat32Array = _noise(21, 0.25, 2)
			var big2: PackedFloat32Array = _noise(22, 0.008, 3)
			for y: int in SIZE:
				for x: int in SIZE:
					var i: int = y * SIZE + x
					# Rozciągnięty szum: próbka z wiersza, uśredniona wzdłuż x.
					var s: float = 0.0
					for k: int in 6:
						s += streak[y * SIZE + posmod(x + k * 7, SIZE)]
					s /= 6.0
					h[i] = s * 0.6
					a[i] = 0.86 + 0.08 * (s - 0.5) + 0.1 * smoothstep(0.3, 0.8, big2[i])
			_scratches(a, h, rng, 220, 0.08)
		Kind.FABRIC:
			# Splot płócienny ok. 5 mm, nierówne nitki, plamy brudu i przetarcia.
			var big3: PackedFloat32Array = _noise(31, 0.01, 4)
			var thread: PackedFloat32Array = _noise(32, 0.5, 1)
			var pitch: float = 5.0
			for y: int in SIZE:
				for x: int in SIZE:
					var i: int = y * SIZE + x
					var u: float = float(x) / pitch
					var v: float = float(y) / pitch
					var cell: int = int(floor(u)) + int(floor(v))
					var wu: float = sin(fposmod(u, 1.0) * PI)
					var wv: float = sin(fposmod(v, 1.0) * PI)
					var over: float = wu if cell % 2 == 0 else wv
					var t: float = over * (0.8 + 0.4 * thread[i])
					h[i] = t
					a[i] = 0.82 + 0.1 * t + 0.08 * smoothstep(0.3, 0.8, big3[i]) - 0.06 * smoothstep(0.6, 0.9, 1.0 - big3[i])
	var alb: Image = Image.create_empty(SIZE, SIZE, false, Image.FORMAT_RGB8)
	var hgt: Image = Image.create_empty(SIZE, SIZE, false, Image.FORMAT_RF)
	for y: int in SIZE:
		for x: int in SIZE:
			var i: int = y * SIZE + x
			var c: float = clampf(a[i], 0.0, 1.0)
			alb.set_pixel(x, y, Color(c, c, c))
			hgt.set_pixel(x, y, Color(h[i], 0.0, 0.0))
	alb.generate_mipmaps()
	_albedo[kind] = ImageTexture.create_from_image(alb)
	var strength: float = 3.0 if kind == Kind.FABRIC else 1.5
	hgt.convert(Image.FORMAT_RGBA8)
	hgt.bump_map_to_normal_map(strength)
	hgt.generate_mipmaps(true)
	_normal[kind] = ImageTexture.create_from_image(hgt)


## Cienkie rysy: jaśniejsze (odsłonięty podkład/metal), lekko wgłębione.
static func _scratches(a: PackedFloat32Array, h: PackedFloat32Array, rng: RandomNumberGenerator, count: int, k: float) -> void:
	for s: int in count:
		var p: Vector2 = Vector2(rng.randf() * SIZE, rng.randf() * SIZE)
		var ang: float = rng.randf() * TAU
		var d: Vector2 = Vector2(cos(ang), sin(ang))
		var ln: int = rng.randi_range(8, 70)
		for t: int in ln:
			var q: Vector2 = p + d * float(t)
			var idx: int = posmod(int(q.y), SIZE) * SIZE + posmod(int(q.x), SIZE)
			a[idx] = minf(a[idx] + k, 1.0)
			h[idx] -= 0.15
