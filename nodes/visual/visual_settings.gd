## Ustawienia wyglądu (oświetlenie, kolor, efekty kamery, brud). Jedna
## wspólna instancja (`current()`), zapisywana w user://grafika.cfg.
## Każdy efekt ma swój przełącznik albo suwak (0 = wyłączony); `cinematic`
## wyłącza całość i przywraca wygląd sprzed zmian (porównanie A/B).
class_name VisualSettings
extends Resource

signal changed_setting

const PATH: String = "user://grafika.cfg"
const SECTION: String = "wyglad"

## Opisy do panelu ustawień: [klucz, etykieta, typ ("bool" albo zakres max)].
const FIELDS: Array = [
	["cinematic", "Wygląd filmowy (całość)", "bool"],
	["grading", "Stonowana paleta kolorów", 1.0],
	["fog", "Mgła i perspektywa powietrzna", 1.5],
	["clouds", "Chmury i niebo zachodu", "bool"],
	["ambient_occlusion", "Cienie kontaktowe (SSAO)", "bool"],
	["eye_adaptation", "Adaptacja oka (ekspozycja)", "bool"],
	["grime", "Brud, olej i zużycie", 1.0],
	["material_tone", "Matowe, wyblakłe farby (jak R88)", "bool"],
	["surface_detail", "Detal powierzchni (farba, metal, płótno)", "bool"],
	["fill_light", "Światło odbite w kabinie", "bool"],
	["camera_shake", "Drgania kamery", 2.0],
	["head_inertia", "Bezwładność głowy (przeciążenia)", 2.0],
	["vignette", "Winieta", 1.0],
	["film_grain", "Ziarno filmowe", 1.0],
	["chromatic_aberration", "Aberracja chromatyczna", 1.0],
	["motion_blur", "Rozmycie ruchu", 1.0],
	["frost", "Szron na brzegach (mróz)", 1.0],
	["newsreel", "Filtr kroniki filmowej", 1.0],
	["mesh_lod", "Wydajność: uproszczone siatki z daleka (LOD)", "bool"],
	["small_shadows", "Wydajność: cienie drobnych detali", "bool"],
	["render_scale", "Wydajność: rozdzielczość 3D (FSR)", 1.0],
	["fps_counter", "Licznik klatek", "bool"],
	["volume", "Głośność gry", 1.0],
]

var cinematic: bool = true
var grading: float = 1.0
var fog: float = 1.0
var clouds: bool = true
var ambient_occlusion: bool = true
var eye_adaptation: bool = true
var grime: float = 1.0
var material_tone: bool = true
var surface_detail: bool = true
var fill_light: bool = true
var camera_shake: float = 1.0
var head_inertia: float = 1.0
var vignette: float = 0.6
var film_grain: float = 0.35
var chromatic_aberration: float = 0.15
var motion_blur: float = 0.5
## Domyślnie bez szronu na brzegach (czysty obraz jak na zrzutach
## referencyjnych 2026-11-28); suwak w F10.
var frost: float = 0.0
var newsreel: float = 0.0
## Wydajność (PerformanceTuning): LOD siatek (wył. = geometria zawsze 1:1),
## cienie obiektów mniejszych niż 15 cm, skala renderowania 3D (50–100%).
var mesh_lod: bool = true
var small_shadows: bool = false
var render_scale: float = 1.0
var fps_counter: bool = false
## Głośność całej gry (magistrala Master); 1 = pełna, jak przed zmianą.
var volume: float = 0.5

static var _current: VisualSettings


static func current() -> VisualSettings:
	if _current == null:
		_current = VisualSettings.new()
		_current.load_file()
	return _current


func set_value(key: String, v: Variant) -> void:
	if get(key) == v:
		return
	set(key, v)
	changed_setting.emit()


func load_file(path: String = PATH) -> void:
	var cfg: ConfigFile = ConfigFile.new()
	if cfg.load(path) != OK:
		return
	for f: Array in FIELDS:
		var k: String = f[0]
		if cfg.has_section_key(SECTION, k):
			var v: Variant = cfg.get_value(SECTION, k)
			if f[2] is String:
				set(k, bool(v))
			else:
				set(k, clampf(float(v), 0.0, float(f[2])))


func save_file(path: String = PATH) -> void:
	var cfg: ConfigFile = ConfigFile.new()
	for f: Array in FIELDS:
		cfg.set_value(SECTION, f[0], get(f[0]))
	cfg.save(path)


func reset_defaults() -> void:
	var d: VisualSettings = VisualSettings.new()
	for f: Array in FIELDS:
		set(f[0], d.get(f[0]))
	changed_setting.emit()
