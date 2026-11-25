## Punkty zaczepienia efektów w układzie samolotu (id -> Transform3D).
##
## Trzy warstwy, każda nadpisuje poprzednią:
##  1. domyślne, wyliczone z danych (piasty silników, zbiorniki, rozpiętość)
##     i stałe położenia stanowisk karabinów B-17F,
##  2. `AircraftData.fx_anchors` (id -> pozycja) w danych samolotu,
##  3. puste węzły w modelu zewnętrznym nazwane `FX_<id>` (np. `FX_engine_2_turbo`)
##     — po wymianie bryły wystarczy dodać je w Blenderze, kod się nie zmienia.
## Oś -Z punktu = kierunek wyrzutu (lufy, wylotu); domyślnie do przodu samolotu.
class_name FxAnchors
extends RefCounted

const MODEL_PREFIX: String = "FX_"

## Lufy B-17F (wylot, kierunek spoczynkowy). Szacunek wg przekroju Pilot Press
## i AN 01-20EF-1; HIST-TODO: rysunki Boeinga. Ogon i wieżyczki: dwie lufy.
const GUNS: Dictionary = {
	&"gun_nose": [Vector3(0.0, -0.45, -9.1), Vector3.FORWARD],
	&"gun_cheek_left": [Vector3(-0.95, -0.35, -7.0), Vector3(-0.7, 0.0, -0.7)],
	&"gun_cheek_right": [Vector3(0.95, -0.35, -7.2), Vector3(0.7, 0.0, -0.7)],
	&"gun_top_left": [Vector3(-0.14, 1.75, -3.6), Vector3.FORWARD],
	&"gun_top_right": [Vector3(0.14, 1.75, -3.6), Vector3.FORWARD],
	&"gun_radio": [Vector3(0.0, 1.35, 2.6), Vector3(0.0, 0.45, 0.9)],
	&"gun_ball_left": [Vector3(-0.12, -1.75, 5.2), Vector3(0.0, -0.3, -1.0)],
	&"gun_ball_right": [Vector3(0.12, -1.75, 5.2), Vector3(0.0, -0.3, -1.0)],
	&"gun_waist_left": [Vector3(-1.35, 0.25, 8.4), Vector3.LEFT],
	&"gun_waist_right": [Vector3(1.35, 0.25, 7.6), Vector3.RIGHT],
	&"gun_tail_left": [Vector3(-0.12, 0.05, 17.3), Vector3.BACK],
	&"gun_tail_right": [Vector3(0.12, 0.05, 17.3), Vector3.BACK],
}

## Inne stałe punkty (układ samolotu). Wnętrze ma prefiks "cabin_".
const FIXED: Dictionary = {
	&"bomb_bay": Vector3(0.0, -1.3, 0.6),
	&"hydraulic": Vector3(0.4, -0.5, -3.4),
	&"oxygen_radio": Vector3(-0.7, -0.2, 3.6),
	&"tail": Vector3(0.0, 0.6, 15.5),
	## Rynna na folię Window w podłodze radia; otwór pistoletu Very w dachu kokpitu.
	&"chaff_chute": Vector3(0.3, -1.25, 3.4),
	&"flare_port": Vector3(0.0, 1.35, -3.9),
	&"fin": Vector3(0.0, 4.0, 15.0),
	&"cabin_cockpit": Vector3(0.0, 0.2, -4.0),
	&"cabin_bomb_bay": Vector3(0.0, -0.6, 0.6),
	&"cabin_radio": Vector3(0.0, -0.2, 3.4),
	&"cabin_waist": Vector3(0.0, -0.2, 7.5),
}


## Wylot spalin/turbosprężarki pod gondolą za skrzydłem (względem piasty).
const TURBO_OFFSET: Vector3 = Vector3(0.0, -0.62, 3.9)
## Klapy osłony silnika (za pierścieniem osłony, z góry).
const COWL_OFFSET: Vector3 = Vector3(0.0, 0.25, 1.35)
## Spód gondoli (wycieki oleju z chłodnicy i zbiornika oleju).
const NACELLE_OFFSET: Vector3 = Vector3(0.0, -0.55, 1.8)


static func defaults(data: AircraftData) -> Dictionary:
	var out: Dictionary = {}
	for i: int in data.engines.size():
		var hub: Vector3 = data.engines[i].position
		var n: int = i + 1
		out[StringName("engine_%d_cowl" % n)] = Transform3D(Basis.IDENTITY, hub + COWL_OFFSET)
		out[StringName("engine_%d_turbo" % n)] = Transform3D(Basis.IDENTITY, hub + TURBO_OFFSET)
		out[StringName("engine_%d_nacelle" % n)] = Transform3D(Basis.IDENTITY, hub + NACELLE_OFFSET)
	for t: TankData in data.tanks:
		# Spód skrzydła pod zbiornikiem (paliwo wycieka w dół i za skrzydło).
		var p: Vector3 = t.position + Vector3(0.0, -0.3, 0.3)
		out[StringName("tank_%s" % t.name)] = Transform3D(Basis.IDENTITY, p)
	var half: float = 0.5 * data.wingspan_m
	if half > 0.0:
		out[&"wing_tip_left"] = Transform3D(Basis.IDENTITY, Vector3(-0.93 * half, 1.15, 0.9))
		out[&"wing_tip_right"] = Transform3D(Basis.IDENTITY, Vector3(0.93 * half, 1.15, 0.9))
	for id: StringName in FIXED:
		out[id] = Transform3D(Basis.IDENTITY, FIXED[id] as Vector3)
	for id: StringName in GUNS:
		var g: Array = GUNS[id]
		out[id] = Transform3D(Basis.looking_at((g[1] as Vector3).normalized(), Vector3.UP
				if absf((g[1] as Vector3).normalized().y) < 0.95 else Vector3.BACK), g[0] as Vector3)
	return out


## Wszystkie warstwy. `model_root` w drzewie sceny pod `aircraft` (albo null).
static func resolve(data: AircraftData, aircraft: Node3D = null, model_root: Node = null) -> Dictionary:
	var out: Dictionary = defaults(data)
	for id: Variant in data.fx_anchors:
		var cur: Transform3D = out.get(StringName(id), Transform3D.IDENTITY)
		out[StringName(id)] = Transform3D(cur.basis, data.fx_anchors[id] as Vector3)
	if model_root != null and aircraft != null and aircraft.is_inside_tree():
		out.merge(from_model(model_root, aircraft), true)
	return out


## Puste węzły `FX_<id>` w modelu (np. z Blendera) w układzie samolotu.
static func from_model(model_root: Node, aircraft: Node3D) -> Dictionary:
	var out: Dictionary = {}
	var inv: Transform3D = aircraft.global_transform.affine_inverse()
	for n: Node in model_root.find_children(MODEL_PREFIX + "*", "Node3D", true, false):
		var id: StringName = StringName(String(n.name).trim_prefix(MODEL_PREFIX).to_lower())
		var t: Transform3D = inv * (n as Node3D).global_transform
		out[id] = t.orthonormalized()
	return out


static func is_cabin(id: StringName) -> bool:
	return String(id).begins_with("cabin_")
