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
	var half: float = 0.5 * SIZE
	for y: int in SIZE:
		for x: int in SIZE:
			var u: float = (x + 0.5 - half) / half
			var v: float = (y + 0.5 - half) / half
			var r: float = sqrt(u * u + v * v)
			var n: float = noise.get_noise_2d(x, y) * 0.5 + 0.5
			var a: float = 0.0
			var shade: float = 1.0
			match kind:
				&"puff":
					# Kłąb: miękka kula z "kalafiorowym" brzegiem i ciemniejszym spodem.
					var edge: float = 0.62 + 0.38 * n
					a = clampf(1.0 - r / edge, 0.0, 1.0)
					a = a * a * (3.0 - 2.0 * a) * (0.55 + 0.45 * n)
					shade = 0.78 + 0.22 * clampf(-v * 0.8 + n * 0.6, 0.0, 1.0)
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
				_:
					a = clampf(1.0 - r, 0.0, 1.0)
					a = a * a * a
			img.set_pixel(x, y, Color(shade, shade, shade, a))
	img.generate_mipmaps()
	return img
