## Tekstury efektów generowane w kodzie (bez plików graficznych):
## kłąb dymu, język ognia, gwiazda błysku wylotowego, boczny stożek
## błysku, iskra. Liczone raz i trzymane w pamięci podręcznej.
class_name FxTextures
extends RefCounted

const SIZE: int = 128

static var _cache: Dictionary = {}


static func puff() -> Texture2D:
	return _tex(&"puff")


static func flame() -> Texture2D:
	return _tex(&"flame")


static func star() -> Texture2D:
	return _tex(&"star")


static func cone() -> Texture2D:
	return _tex(&"cone")


static func spark() -> Texture2D:
	return _tex(&"spark")


static func ring() -> Texture2D:
	return _tex(&"ring")


## Dziura po pocisku/odłamku (kalkomania): czarny środek, postrzępiona
## jasna krawędź rozerwanej blachy, okopcenie dookoła.
static func hole() -> Texture2D:
	return _tex(&"hole")


## Okopcenie po pożarze (kalkomania, czarne plamy z przejrzystym brzegiem).
static func scorch() -> Texture2D:
	return _tex(&"scorch")


## Smuga oleju na poszyciu (wydłużona wzdłuż V: od wycieku do tyłu).
static func streak() -> Texture2D:
	return _tex(&"streak")


## Szum bezszwowy (falowanie powietrza nad ogniem i wydechem).
static func noise() -> Texture2D:
	if not _cache.has(&"noise"):
		var nt: NoiseTexture2D = NoiseTexture2D.new()
		nt.width = 128
		nt.height = 128
		nt.seamless = true
		var fn: FastNoiseLite = FastNoiseLite.new()
		fn.frequency = 0.03
		nt.noise = fn
		_cache[&"noise"] = nt
	return _cache[&"noise"] as Texture2D


static func _tex(kind: StringName) -> Texture2D:
	if not _cache.has(kind):
		_cache[kind] = ImageTexture.create_from_image(make_image(kind))
	return _cache[kind] as Texture2D


## Obraz RGBA (biały, kształt w kanale alfa; kolor daje cząstka).
static func make_image(kind: StringName) -> Image:
	var img: Image = Image.create_empty(SIZE, SIZE, true, Image.FORMAT_RGBA8)
	var noise: FastNoiseLite = FastNoiseLite.new()
	noise.noise_type = FastNoiseLite.TYPE_SIMPLEX_SMOOTH
	noise.seed = 1944
	noise.frequency = 0.045
	noise.fractal_octaves = 4
	var warp: FastNoiseLite = FastNoiseLite.new()
	warp.seed = 7
	warp.frequency = 0.02
	var half: float = 0.5 * SIZE
	for y: int in SIZE:
		for x: int in SIZE:
			var u: float = (x + 0.5 - half) / half
			var v: float = (y + 0.5 - half) / half
			var r: float = sqrt(u * u + v * v)
			# Szum z zawinięciem domeny: kłęby "kłębią się", a nie są plamami.
			var wx: float = warp.get_noise_2d(x, y) * 18.0
			var wy: float = warp.get_noise_2d(x + 300.0, y) * 18.0
			var n: float = noise.get_noise_2d(x + wx, y + wy) * 0.5 + 0.5
			var a: float = 0.0
			var shade: float = 1.0
			match kind:
				&"puff":
					# Kłąb: miękka kula z "kalafiorowym" brzegiem i ciemniejszym spodem.
					var edge: float = 0.58 + 0.42 * n
					a = clampf(1.0 - r / edge, 0.0, 1.0)
					a = a * a * (3.0 - 2.0 * a) * (0.5 + 0.5 * n)
					# Udawane oświetlenie kuli z góry (słońce): jaśniejsza góra kłębu,
					# ciemniejszy spód i zagłębienia w szumie.
					var h: float = sqrt(maxf(0.0, 1.0 - r * r))
					var nrm: Vector3 = Vector3(u, -v, h + 0.3).normalized()
					var lam: float = clampf(nrm.dot(Vector3(-0.35, 0.8, 0.5).normalized()), 0.0, 1.0)
					shade = clampf(0.55 + 0.35 * lam + 0.25 * (n - 0.5), 0.3, 1.0)
				&"flame":
					# Język ognia: jasny rdzeń, poszarpany brzeg (szum).
					var e: float = 0.55 + 0.45 * n
					a = clampf(1.0 - r / e, 0.0, 1.0)
					a = pow(a, 1.4) * (0.6 + 0.4 * n)
				&"star":
					# Gwiazda błysku z przodu lufy: 5 nierównych promieni (perforowany tłumik).
					var ang: float = atan2(v, u)
					var rays: float = pow(absf(cos(ang * 2.5 + 0.3)), 6.0) * (0.75 + 0.25 * sin(ang * 7.0))
					var core: float = clampf(1.0 - r / 0.32, 0.0, 1.0)
					var ray: float = clampf(1.0 - r / (0.35 + 0.65 * rays), 0.0, 1.0)
					a = clampf(core * core + ray * ray * 0.9, 0.0, 1.0) * (0.7 + 0.3 * n)
				&"cone":
					# Błysk z boku: stożek wzdłuż osi u (od wylotu w lewo do prawej).
					var along: float = (u + 1.0) * 0.5
					var width: float = 0.08 + 0.55 * along * (1.0 - along) * 2.0
					var across: float = absf(v) / maxf(width, 0.01)
					a = clampf(1.0 - across, 0.0, 1.0) * clampf(1.0 - absf(along - 0.35) / 0.65, 0.0, 1.0)
					a = pow(a, 1.2) * (0.6 + 0.4 * n)
				&"ring":
					# Fala uderzeniowa / pierścień kurzu: jasny brzeg, pusty środek.
					a = clampf(1.0 - absf(r - 0.85) / 0.12, 0.0, 1.0) * (0.5 + 0.5 * n)
				&"hole":
					var jag: float = 0.16 + 0.1 * n
					var soot: float = clampf(1.0 - (r - jag) / (0.75 - jag), 0.0, 1.0)
					if r < jag:
						img.set_pixel(x, y, Color(0.01, 0.01, 0.01, 1.0))
					elif r < jag + 0.07 + 0.06 * n:
						# Wywinięta, goła blacha (aluminium) na krawędzi.
						img.set_pixel(x, y, Color(0.75, 0.75, 0.72, 1.0))
					else:
						img.set_pixel(x, y, Color(0.05, 0.045, 0.04, soot * soot * (0.4 + 0.6 * n)))
					continue
				&"scorch":
					var e2: float = 0.5 + 0.5 * n
					a = clampf(1.0 - r / e2, 0.0, 1.0)
					img.set_pixel(x, y, Color(0.03, 0.025, 0.02, pow(a, 0.7) * 0.9))
					continue
				&"streak":
					# u w poprzek (wąsko), v wzdłuż: gęsto przy wycieku (v=-1), rzednie do tyłu.
					var along2: float = (v + 1.0) * 0.5
					var w2: float = 0.25 + 0.5 * along2
					var across2: float = absf(u + 0.15 * (n - 0.5)) / w2
					a = clampf(1.0 - across2, 0.0, 1.0) * (1.0 - along2) * (0.5 + 0.5 * n)
					img.set_pixel(x, y, Color(0.08, 0.05, 0.02, clampf(a * 1.4, 0.0, 0.95)))
					continue
				_:
					a = clampf(1.0 - r, 0.0, 1.0)
					a = a * a * a
			img.set_pixel(x, y, Color(shade, shade, shade, a))
	img.generate_mipmaps()
	return img
