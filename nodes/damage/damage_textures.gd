## Proceduralne tekstury uszkodzeń (bez plików graficznych): przestrzelina
## w blasze (ciemny otwór, poszarpany brzeg, pierścień gołego aluminium,
## płatki), poświata nieba przez otwór, pajęczyna pęknięć szyby, osmalenie.
## Kilka wariantów na rodzaj, generowane leniwie i trzymane w pamięci.
class_name DamageTextures
extends RefCounted

const VARIANTS: int = 6

static var _cache: Dictionary = {}


static func hole_albedo(seed: int) -> ImageTexture:
	return _cached("hole_%d" % posmod(seed, VARIANTS), func() -> Image: return _hole(posmod(seed, VARIANTS), false))


static func hole_emission(seed: int) -> ImageTexture:
	return _cached("glow_%d" % posmod(seed, VARIANTS), func() -> Image: return _hole(posmod(seed, VARIANTS), true))


static func cracks(seed: int, shattered: bool) -> ImageTexture:
	var k: String = "crack_%d_%s" % [posmod(seed, VARIANTS), shattered]
	return _cached(k, func() -> Image: return _cracks(posmod(seed, VARIANTS), shattered))


static func scorch(seed: int) -> ImageTexture:
	return _cached("scorch_%d" % posmod(seed, VARIANTS), func() -> Image: return _scorch(posmod(seed, VARIANTS)))


static func _cached(key: String, make: Callable) -> ImageTexture:
	if not _cache.has(key):
		var img: Image = make.call()
		img.generate_mipmaps()
		_cache[key] = ImageTexture.create_from_image(img)
	return _cache[key]


## Poszarpany promień otworu dla kąta a (0..1 = pełny promień).
static func _jag(a: float, s: float) -> float:
	return 0.72 + 0.14 * sin(5.0 * a + s) + 0.09 * sin(11.0 * a + 2.3 * s) + 0.05 * sin(23.0 * a + 4.1 * s)


## Otwór (albedo: ciemny środek, pierścień metalu, płatki) albo poświata
## (emisja: jasne niebo przez otwór, przezroczyste dookoła).
static func _hole(v: int, glow: bool) -> Image:
	var n: int = 128
	var img: Image = Image.create_empty(n, n, false, Image.FORMAT_RGBA8)
	var s: float = float(v) * 1.7 + 0.3
	for y: int in n:
		for x: int in n:
			var p: Vector2 = Vector2(x + 0.5, y + 0.5) / n * 2.0 - Vector2.ONE
			var r: float = p.length()
			var a: float = atan2(p.y, p.x)
			var rj: float = 0.34 * _jag(a, s)
			var c: Color = Color(0, 0, 0, 0)
			if glow:
				if r < rj:
					c = Color(0.85, 0.9, 1.0, 1.0)
				elif r < rj * 1.15:
					c = Color(0.5, 0.55, 0.6, (rj * 1.15 - r) / (rj * 0.15))
			else:
				var petal: float = maxf(0.0, sin(7.0 * a + s * 3.0)) * 0.25
				if r < rj:
					c = Color(0.02, 0.02, 0.02, 1.0)
				elif r < rj * (1.35 + petal):
					# Wywinięte płatki blachy i goła krawędź (jasne aluminium).
					var t: float = (r - rj) / (rj * (0.35 + petal))
					c = Color(0.82, 0.82, 0.8, 1.0).lerp(Color(0.45, 0.46, 0.44, 1.0), t)
				elif r < rj * 2.2:
					# Zdarta farba i rysy wokół otworu.
					var t2: float = (r - rj * 1.35) / (rj * 0.85)
					c = Color(0.62, 0.63, 0.6, (1.0 - t2) * 0.85)
			img.set_pixel(x, y, c)
	return img


## Pajęczyna pęknięć: promieniste rysy od punktu uderzenia z pierścieniami;
## rozbita szyba ma wyrwany środek.
static func _cracks(v: int, shattered: bool) -> Image:
	var n: int = 256
	var img: Image = Image.create_empty(n, n, false, Image.FORMAT_RGBA8)
	img.fill(Color(1, 1, 1, 0))
	var rng: RandomNumberGenerator = RandomNumberGenerator.new()
	rng.seed = 9137 + v * 31 + (1000 if shattered else 0)
	var c0: Vector2 = Vector2(n, n) * 0.5
	var rays: int = 14 if shattered else 9
	for k: int in rays:
		var ang: float = TAU * k / rays + rng.randf_range(-0.2, 0.2)
		var p: Vector2 = c0
		var length: float = n * rng.randf_range(0.3, 0.5)
		var steps: int = int(length / 2.0)
		for i: int in steps:
			ang += rng.randf_range(-0.12, 0.12)
			p += Vector2(cos(ang), sin(ang)) * 2.0
			_dot(img, p, 1, Color(0.95, 0.97, 1.0, 0.85))
			# Odgałęzienia.
			if rng.randf() < 0.025:
				var q: Vector2 = p
				var a2: float = ang + rng.randf_range(-1.0, 1.0)
				for j: int in rng.randi_range(6, 20):
					q += Vector2(cos(a2), sin(a2)) * 2.0
					_dot(img, q, 0, Color(0.95, 0.97, 1.0, 0.7))
	# Pierścienie pęknięć wokół punktu uderzenia.
	for ring: int in (4 if shattered else 2):
		var rr: float = n * (0.06 + 0.07 * ring) * rng.randf_range(0.85, 1.15)
		for i: int in int(TAU * rr / 1.5):
			var a: float = float(i) * 1.5 / rr
			var wob: float = rr * (1.0 + 0.08 * sin(a * 7.0 + ring))
			if rng.randf() < 0.8:
				_dot(img, c0 + Vector2(cos(a), sin(a)) * wob, 0, Color(0.95, 0.97, 1.0, 0.6))
	# Zmętnienie przy samym uderzeniu, wyrwany środek przy rozbitej szybie.
	for y: int in n:
		for x: int in n:
			var d: float = Vector2(x, y).distance_to(c0) / n
			var c: Color = img.get_pixel(x, y)
			if shattered and d < 0.11 * (0.8 + 0.2 * sin(atan2(y - c0.y, x - c0.x) * 9.0)):
				img.set_pixel(x, y, Color(0, 0, 0, 0))
			elif d < 0.05:
				img.set_pixel(x, y, Color(0.9, 0.92, 0.95, maxf(c.a, 0.75 - d * 8.0)))
	return img


static func _scorch(v: int) -> Image:
	var n: int = 128
	var img: Image = Image.create_empty(n, n, false, Image.FORMAT_RGBA8)
	var s: float = float(v) * 2.1
	for y: int in n:
		for x: int in n:
			var p: Vector2 = Vector2(x + 0.5, y + 0.5) / n * 2.0 - Vector2.ONE
			var r: float = p.length() / (0.9 * (0.8 + 0.2 * sin(atan2(p.y, p.x) * 6.0 + s)))
			var a: float = clampf(1.0 - r, 0.0, 1.0)
			img.set_pixel(x, y, Color(0.05, 0.04, 0.03, a * a * 0.9))
	return img


static func _dot(img: Image, p: Vector2, rad: int, c: Color) -> void:
	for dy: int in range(-rad, rad + 1):
		for dx: int in range(-rad, rad + 1):
			var x: int = int(p.x) + dx
			var y: int = int(p.y) + dy
			if x >= 0 and y >= 0 and x < img.get_width() and y < img.get_height():
				img.set_pixel(x, y, c)
