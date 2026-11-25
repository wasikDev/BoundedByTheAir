## Trafienie płatowca (docs/AIRFRAME.md §3) w układzie samolotu.
## Deterministyczne: z tym samym `seed` host i klienci odtwarzają te same
## odłamki, dziury i pęknięcia.
class_name HitEvent
extends RefCounted

enum Kind {
	## Pocisk zwykły / przeciwpancerny (7,92 mm, 13 mm).
	BALL,
	## Zapalający: zapłon w strefie (S7).
	INCENDIARY,
	## Odłamkowo-burzący (20 mm MG 151, 30 mm): podmuch + odłamki.
	HE,
	## Odłamek flak (lub rozproszenie po wybuchu).
	FRAGMENT,
}

var kind: Kind = Kind.BALL
## Punkt wejścia toru (poza płatowcem albo na poszyciu) i kierunek lotu.
var origin: Vector3 = Vector3.ZERO
var direction: Vector3 = Vector3.FORWARD
## Kaliber / średnica odłamka [m] i energia kinetyczna [J].
var caliber_m: float = 0.0079
var energy_j: float = 3500.0
## Ładunek HE [kg TNT] (0 = brak); zapalnik: wybuch po pierwszej przeszkodzie.
var he_kg: float = 0.0
var seed: int = 1
## Maksymalna długość toru przez samolot [m].
var max_range_m: float = 40.0


static func make(p_kind: Kind, p_origin: Vector3, p_dir: Vector3, p_caliber_m: float, p_energy_j: float, p_seed: int = 1) -> HitEvent:
	var h: HitEvent = HitEvent.new()
	h.kind = p_kind
	h.origin = p_origin
	h.direction = p_dir.normalized()
	h.caliber_m = p_caliber_m
	h.energy_j = p_energy_j
	h.seed = p_seed
	return h


## Typowe pociski myśliwców Luftwaffe (HIST-TODO: energie u wylotu z
## odległości walki ~300 m).
static func mg131(p_origin: Vector3, p_dir: Vector3, p_seed: int = 1) -> HitEvent:
	return make(Kind.BALL, p_origin, p_dir, 0.013, 9000.0, p_seed)


static func mg17(p_origin: Vector3, p_dir: Vector3, p_seed: int = 1) -> HitEvent:
	return make(Kind.BALL, p_origin, p_dir, 0.0079, 2800.0, p_seed)


static func mg151_he(p_origin: Vector3, p_dir: Vector3, p_seed: int = 1) -> HitEvent:
	var h: HitEvent = make(Kind.HE, p_origin, p_dir, 0.02, 25000.0, p_seed)
	h.he_kg = 0.0186  # Minengeschoss (pentryt), HIST-TODO
	return h
