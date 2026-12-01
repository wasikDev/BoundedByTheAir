## Postacie załogi (paczka użytkownika B17F_R83, folder Rigi; ta sama
## geometria co R79): dziesięć figur ze szkieletem FK (18 kości, poza
## stanowiska jako spoczynek szkieletu) na stanowiskach
## obsadzonych przez załogę AI. Figura stoi na stanowisku, dopóki nie
## zajmie go gracz: kiedy gracz siada (F), figura znika, a stanowisko
## wiąże stery albo broń jak dotąd. Po wstaniu figura wraca.
##
## Ustawienie: oko figury (z siatki "Nos" modelu) w punkcie oka gracza
## siedzącego na stanowisku (pozycja stanowiska + CrewMember.EYE_HEIGHT),
## twarz w kierunku stanowiska (station_yaw_deg). Karabiny ruchome (burty,
## ogon): oko przy celowniku karabinu w spoczynku, twarz wzdłuż lufy. Wieżyczki: figura w
## węźle obrotu (górna: azymut, kula: cała kula), więc obraca się z nią.
## Pliki GLB: +Y w górę, twarz ku +Z, początek na podłodze pod postacią
## (CZYTAJ.txt paczki), skala 1:1.
##
## Strzelcy burtowi i bombardier (on_floor) stają stopami na podłodze
## pod sobą (promień w przestrzeni kadłuba HullSpace w pierwszym kroku
## fizyki): oko przy celowniku jest niżej niż oko stojącej postaci,
## więc bez tego nogi wystawałyby przez poszycie. "fit": gdy strop nad
## postacią (promień w górę) jest niżej niż jej czubek, figura jest
## zmniejszana do MIN_FIT_SCALE (burty R75: ok. 1.43 m od podłogi do
## stropu przy oknach, postać ma 1.70 m; HIST-TODO, do decyzji użytkownika).
##
## Figury nie mają kolizji (gracz przechodzi przez nie): figura chowa się,
## gdy gracz stanie w jej obrysie, żeby kamera nie była w środku postaci.
##
## Ruch (CrewFigures.Life): kości Neck i Head (spojrzenie, tułów Spine
## skręca się trochę za wzrokiem): postać rozgląda się, zerka na przyrządy
## i drugiego pilota, odwraca się do gracza, który podejdzie, i do błysków
## flaku. Ciało (stojący: węzeł "Body" wokół stóp, siedzący: kość Spine,
## nogi zostają) przechyla się na sprężynie z przeciążeniem
## z FDM (zakręt, przechył, turbulencja), drga od wstrząsów (FxWorld.shake)
## i lekko oddycha. Strzelcy AI przeszukują niebo swoim karabinem albo
## wieżyczką i odwracają się razem z bronią; po wybuchu flaku kierują ją
## w jego stronę. Gdy na stanowisku siedzi gracz, broń prowadzi gracz.
class_name CrewFigures
extends Node3D

const DIR: String = "res://assets/models/b17g/crew/"
## Stanowisko -> plik i poprawka położenia oka [m, układ stanowiska:
## x w prawo, y w górę, z do tyłu] oraz pochylenia [°, wokół osi x].
## Stanowiska bez figury (nos, policzek, .30 radia) obsadzają w tej
## samej chwili bombardier, nawigator i radiooperator.
const FIGURES: Dictionary = {
	&"pilot": {"file": "r83_pilot.glb"},
	&"copilot": {"file": "r83_drugi_pilot.glb"},
	&"navigator": {"file": "r83_nawigator.glb"},
	&"bombardier": {"file": "r83_bombardier.glb", "on_floor": true, "fit": true},
	&"radio": {"file": "r83_radiotelegrafista.glb"},
	&"top_turret": {"file": "r83_mechanik.glb", "turret": &"TopTurret"},
	# Kula: zwinięta postać odchylona o 20° do tyłu i wpisana w kulę
	# (fit_center: środek najmniejszej kuli obejmującej figurę po odchyleniu,
	# w jej układzie; promień 0.59 m). Wnętrze kuli Sperry ma ok. 0.49 m
	# promienia, więc figura jest tu w skali 0.82 (HIST-TODO: strzelcy kuli
	# byli najniżsi w załodze, ale 1:1 postać wystaje przez poszycie).
	# Obraca się z kulą w obu osiach.
	&"ball_turret": {"file": "r83_strzelec_dolny.glb", "turret": &"BallTurret", "tilt_deg": -20.0,
			"fit_center": Vector3(0.0, 0.794, 0.063), "scale": 0.82},
	# Burty: pochyleni do celownika (crouch), skala tylko gdy i tak strop za nisko.
	&"waist_left": {"file": "r83_strzelec_lewa_burta.glb", "on_floor": true, "crouch": true, "fit": true},
	&"waist_right": {"file": "r83_strzelec_prawa_burta.glb", "on_floor": true, "crouch": true, "fit": true},
	# Ogon (komora R80): oko przy celowniku (gun_eyes, 0.5 m nad
	# klęcznikami), a klęcząca postać ma 1.17 m od kolan do oka, więc nie
	# klęczy na poduszkach: kolana i stopy schodzą pod pomost, w stożku
	# ogona (z zewnątrz ich nie widać). Na klęcznikach głowa przebija dach
	# kabiny ogonowej.
	&"tail": {"file": "r83_strzelec_ogonowy.glb"},
}
## Karabiny bez własnej postaci i kto z nich strzela w walce (B-17F):
## bombardier — nos, nawigator — policzkowe, radiooperator — .30 w dachu.
## Strzelec AI prowadzi je, gdy ta osoba jest przytomna i nie gra nią
## gracz (postać zostaje przy stole — HIST-TODO: przejście do karabinu).
const GUN_CREW: Dictionary = {&"nose_gun": &"bombardier", &"cheek_gun": &"navigator", &"radio_gun": &"radio"}
## Przechył tułowia osuniętej postaci [rad, do przodu].
const SLUMP_UNCONSCIOUS: float = 0.5
const SLUMP_DEAD: float = 0.75
## Gracz bliżej niż to (w poziomie) od oka figury: figura schowana.
const HIDE_RADIUS: float = 0.42
## Najmniejsza skala figury dopasowanej do stropu ("fit").
const MIN_FIT_SCALE: float = 0.8
## Najgłębsze pochylenie strzelca przy karabinie (spadek oka) [m].
const MAX_CROUCH_DROP: float = 0.35
## Odstęp czubka głowy od stropu [m].
const HEAD_ROOM: float = 0.03

## Gracz (ustawia PlayerCrewController.setup); null = figury zawsze widoczne.
var observer: CrewMember
## Widok z zewnątrz: figura stanowiska gracza zostaje (ktoś tam siedzi).
var observer_outside: bool = false
## Stanowisko -> korzeń figury.
var figures: Dictionary = {}
## Strzelcy AI poruszają bronią (przeszukiwanie nieba, reakcja na flak).
## Tylko gdy jest gracz (observer), żeby testy broni miały ją w spoczynku.
var ai_guns: bool = true
var _hull: HullSpace
var _to_floor: Array[Node3D] = []
## Stanowisko -> Life (stan ruchu figury).
var _life: Dictionary = {}
var _aircraft: AircraftNode
var _t: float = 0.0
var _fx_connected: bool = false


static func available() -> bool:
	return ResourceLoader.exists(DIR + String(FIGURES[&"pilot"]["file"]))


## Figury na stanowiskach z `interior`; `weapons`: broń stanowisk (wieżyczki
## i karabiny ruchome w układzie tego węzła). Węzeł w układzie samolotu.
func build(interior: InteriorData, weapons: Array[CrewWeapon], hull: HullSpace = null) -> void:
	_hull = hull
	var turrets: Dictionary = {}
	var by_station: Dictionary = {}
	for w: CrewWeapon in weapons:
		if w is PoweredTurret:
			turrets[StringName(w.name)] = w
		elif w is FlexibleGun and w.station != &"":
			by_station[w.station] = w
	name = "CrewFigures"
	var cache: Dictionary = {}
	for st: StringName in FIGURES:
		var i: int = interior.station_index(st)
		var spec: Dictionary = FIGURES[st]
		var path: String = DIR + String(spec["file"])
		if i < 0 or not ResourceLoader.exists(path):
			continue
		var fig: Node3D = (load(path) as PackedScene).instantiate() as Node3D
		fig.name = "Figure_" + String(st)
		_tame(fig, cache)
		var eye: Vector3 = figure_eye(fig)
		fig.set_meta(&"eye", eye)
		fig.set_meta(&"fit", spec.get("fit", false))
		fig.set_meta(&"crouch", spec.get("crouch", false))
		fig.set_meta(&"top", _figure_top(fig))
		var tilt: float = deg_to_rad(float(spec.get("tilt_deg", 0.0)))
		var fix: Vector3 = spec.get("eye_fix", Vector3.ZERO)
		var turret: PoweredTurret = turrets.get(spec.get("turret", &""), null) as PoweredTurret
		var parent: Node3D = self
		var place: Transform3D
		if turret != null:
			# Układ wieżyczki: -Z = lufy, figura (twarz +Z) obrócona o 180°.
			parent = turret.figure_mount(st == &"ball_turret")
			var b: Basis = Basis(Vector3.UP, PI) * Basis(Vector3.RIGHT, tilt)
			if spec.has("fit_center"):
				var k: float = float(spec.get("scale", 1.0))
				var ctr: Vector3 = spec["fit_center"]
				place = Transform3D(Basis(Vector3.UP, PI).scaled(Vector3.ONE * k) * Basis(Vector3.RIGHT, tilt),
						fix - Basis(Vector3.UP, PI) * (ctr * k))
			else:
				place = Transform3D(b, turret.eye_local + fix - b * eye)
		else:
			var yaw: float = deg_to_rad(interior.station_yaw_deg[i])
			var eye_at: Vector3 = interior.station_positions[i] + Vector3(0.0, CrewMember.EYE_HEIGHT, 0.0)
			var gun: FlexibleGun = by_station.get(st, null) as FlexibleGun
			if gun != null:
				var d: Vector3 = gun.barrel_direction()
				yaw = atan2(-d.x, -d.z)
				eye_at = gun.sight_eye_point()
			# Gracz patrzy w -Z przy look_yaw; figura patrzy w +Z: +180°.
			var b: Basis = Basis(Vector3.UP, yaw + PI) * Basis(Vector3.RIGHT, tilt)
			place = Transform3D(b, eye_at + Basis(Vector3.UP, yaw) * fix - b * eye)
		fig.transform = place
		parent.add_child(fig)
		figures[st] = fig
		var life: Life = Life.new(fig, st, String(spec["file"]).contains("pilot") and not String(spec["file"]).contains("strzelec"))
		if turret != null:
			life.weapon = turret
		else:
			life.weapon = by_station.get(st, null) as FlexibleGun
		_life[st] = life
		if spec.get("on_floor", false) and parent == self:
			_to_floor.append(fig)


func _physics_process(_dt: float) -> void:
	if _to_floor.is_empty() or _hull == null or not _hull.space.is_valid():
		set_physics_process(false)
		return
	var ds: PhysicsDirectSpaceState3D = PhysicsServer3D.space_get_direct_state(_hull.space)
	if ds == null:
		return
	for fig: Node3D in _to_floor:
		var eye: Vector3 = fig.transform * (fig.get_meta(&"eye") as Vector3)
		var from: Vector3 = Vector3(fig.position.x, eye.y, fig.position.z)
		var hit: Dictionary = ds.intersect_ray(PhysicsRayQueryParameters3D.create(from, from + Vector3.DOWN * 2.5))
		if hit.is_empty():
			continue
		var floor_y: float = (hit.position as Vector3).y
		fig.position.y = floor_y
		if fig.get_meta(&"crouch", false):
			_crouch_to_gun(fig, floor_y)
		if not fig.get_meta(&"fit", false):
			continue
		var head: Vector3 = fig.transform * (fig.get_meta(&"eye") as Vector3)
		var up_from: Vector3 = Vector3(head.x, floor_y + 0.05, head.z)
		var roof: Dictionary = ds.intersect_ray(PhysicsRayQueryParameters3D.create(up_from, up_from + Vector3.UP * 2.5))
		if roof.is_empty():
			continue
		var room: float = (roof.position as Vector3).y - floor_y - HEAD_ROOM
		var k: float = clampf(room / float(fig.get_meta(&"top")), MIN_FIT_SCALE, 1.0)
		if k < 1.0:
			fig.basis = fig.basis.orthonormalized().scaled_local(Vector3.ONE * k)
	_to_floor.clear()
	set_physics_process(false)


## Strzelec przy karabinie ruchomym pochyla się (kolana, biodra) w stronę
## celownika, zamiast stać wyprostowany nad bronią: karabiny burt wiszą
## nisko (celownik ok. 0.9 m nad podłogą), więc oko schodzi najwyżej o
## MAX_CROUCH_DROP (głębszy przysiad wygląda nienaturalnie i wypycha
## postać na środek przejścia). Ręce na uchwytach.
func _crouch_to_gun(fig: Node3D, floor_y: float) -> void:
	var st: StringName = figures.find_key(fig)
	var life: Life = _life.get(st, null) as Life
	if life == null or life.skeleton == null or not (life.weapon is FlexibleGun):
		return
	var eye_rest: Vector3 = fig.get_meta(&"eye_rest", fig.get_meta(&"eye"))
	var want: float = maxf((life.weapon as FlexibleGun).sight_eye_point().y - floor_y, eye_rest.y - MAX_CROUCH_DROP)
	var lo: float = 0.0
	var hi: float = 1.0
	if life.set_crouch(1.0).y < want:
		for i: int in 18:
			var mid: float = 0.5 * (lo + hi)
			if life.set_crouch(mid).y > want:
				lo = mid
			else:
				hi = mid
	var before: Vector3 = fig.transform * (fig.get_meta(&"eye") as Vector3)
	var eye: Vector3 = life.set_crouch(hi)
	fig.set_meta(&"eye", eye)
	# Oko zostaje nad tym samym miejscem (przy celowniku), ciało cofa się.
	var after: Vector3 = fig.transform * eye
	fig.position += Vector3(before.x - after.x, 0.0, before.z - after.z)
	life.hands_on_gun = true


## Oko figury w jej układzie: nad nasadą nosa, ok. 7 cm za jego czubkiem.
static func figure_eye(fig: Node3D) -> Vector3:
	var nose: MeshInstance3D = fig.find_child("Nos", true, false) as MeshInstance3D
	if nose == null:
		return Vector3(0.0, 1.2, 0.05)
	var box: AABB = _local_box(fig, nose)
	var c: Vector3 = box.get_center()
	return Vector3(c.x, c.y + 0.035, box.end.z - 0.075)


## Wysokość czubka figury nad jej początkiem (podłogą).
static func _figure_top(fig: Node3D) -> float:
	var top: float = 0.0
	for n: Node in fig.find_children("*", "MeshInstance3D", true, false):
		top = maxf(top, _local_box(fig, n as MeshInstance3D).end.y)
	return top


static func _local_box(root: Node3D, mi: MeshInstance3D) -> AABB:
	var t: Transform3D = Transform3D.IDENTITY
	var n: Node = mi
	while n != null and n != root:
		t = (n as Node3D).transform * t
		n = n.get_parent()
	return t * mi.get_aabb()


func _process(dt: float) -> void:
	_t += dt
	_animate(dt)
	if observer == null:
		return
	var seated: StringName = &""
	if observer.state == CrewMember.State.SEATED and not observer_outside:
		seated = observer.station_name()
	var eye: Vector3 = observer.position
	for st: StringName in figures:
		var fig: Node3D = figures[st]
		var show: bool = st != seated
		if show and not observer_outside and observer.state != CrewMember.State.SEATED:
			var head: Vector3 = _in_aircraft(fig) * (fig.get_meta(&"eye") as Vector3)
			show = Vector2(head.x - eye.x, head.z - eye.z).length() > HIDE_RADIUS \
					or absf(head.y - (eye.y + observer.eye_height())) > 0.9
		fig.visible = show


## Położenie figury w układzie samolotu (figury wieżyczek są w węzłach obrotu).
func _in_aircraft(fig: Node3D) -> Transform3D:
	var t: Transform3D = fig.transform
	var n: Node = fig.get_parent()
	while n != null and n != get_parent():
		if n is Node3D:
			t = (n as Node3D).transform * t
		n = n.get_parent()
	return t


## Materiały paczki: jednolite kolory PBR bez tekstur. Lekko matowe
## i bez połysku metalu (tkanina, skóra), wspólne między figurami.
static func _tame(fig: Node3D, cache: Dictionary) -> void:
	for n: Node in fig.find_children("*", "MeshInstance3D", true, false):
		var mi: MeshInstance3D = n as MeshInstance3D
		if mi.mesh == null:
			continue
		for s: int in mi.mesh.get_surface_count():
			var m: StandardMaterial3D = mi.mesh.surface_get_material(s) as StandardMaterial3D
			if m == null:
				continue
			var key: String = m.resource_name
			if not cache.has(key):
				var c: StandardMaterial3D = m.duplicate() as StandardMaterial3D
				if key != "Soczewka" and key != "Okucie":
					c.metallic = 0.0
					c.roughness = maxf(c.roughness, 0.75)
				cache[key] = c
			mi.set_surface_override_material(s, cache[key])


# --- Ruch figur ---------------------------------------------------------

func _animate(dt: float) -> void:
	if _aircraft == null:
		var p: Node = get_parent()
		while p != null and not (p is AircraftNode):
			p = p.get_parent()
		_aircraft = p as AircraftNode
	if not _fx_connected:
		_connect_fx()
	var player_station: StringName = &""
	var player_eye: Vector3 = Vector3(NAN, NAN, NAN)
	if observer != null:
		if observer.state == CrewMember.State.SEATED:
			player_station = observer.station_name()
		elif not observer_outside:
			player_eye = observer.position + Vector3(0.0, observer.eye_height(), 0.0)
	for st: StringName in _life:
		var life: Life = _life[st]
		if not life.fig.is_inside_tree():
			continue
		var to_air: Transform3D = _in_aircraft(life.fig)
		var g_eff: Vector3 = Vector3.DOWN * FlightModel.G
		if _aircraft != null and _aircraft.fm != null:
			g_eff = CrewMotion.effective_gravity(_aircraft.fm.state, to_air.origin - _aircraft.fm.cg)
		life.slump = _slump_for(st)
		var gun_ai: bool = ai_guns and observer != null and st != player_station and life.slump <= 0.0
		if life.weapon != null and st != player_station:
			# Strzelec AI: cel z CombatHits, spust tylko na nieobsadzonym
			# przez gracza stanowisku (gracz sam naciska swój).
			var shooting: bool = false
			life.engaged = false
			if gun_ai and _aircraft != null:
				var ch: CombatHits = CombatHits.of(self)
				if ch != null and not ch.fighters.is_empty():
					if life.gunner == null:
						life.gunner = GunnerAI.new(hash(String(st)) + 17)
					life.engaged = life.gunner.step(dt, life.weapon, _aircraft, ch.fighters)
					shooting = life.gunner.firing
			if life.weapon.trigger != shooting:
				life.weapon.trigger = shooting
		life.update(dt, _t, to_air, g_eff, player_eye, gun_ai)
	_drive_desk_guns(dt, player_station)


## Karabiny bez postaci (GUN_CREW): strzelec AI tej osoby, jeśli przytomna.
var _desk_guns: Dictionary = {}
var _desk_gunners: Dictionary = {}


func _drive_desk_guns(dt: float, player_station: StringName) -> void:
	if _aircraft == null:
		return
	if _desk_guns.is_empty():
		for n: Node in _aircraft.find_children("*", "CrewWeapon", true, false):
			var w: CrewWeapon = n as CrewWeapon
			if GUN_CREW.has(w.station):
				_desk_guns[w.station] = w
	var player_person: StringName = PlayerEquipment.OXY_STATION.get(String(player_station), &"")
	var ch: CombatHits = null
	for gst: Variant in _desk_guns:
		var w: CrewWeapon = _desk_guns[gst]
		var person: StringName = GUN_CREW[gst]
		var shooting: bool = false
		if gst == player_station:
			continue
		if person != player_person:
			var c: CrewOxygen = _aircraft.fm.oxygen.member(PlayerEquipment.OXY_STATION.get(String(person), &"")) if _aircraft.fm.oxygen != null else null
			if ai_guns and observer != null and (c == null or c.conscious):
				if ch == null:
					ch = CombatHits.of(self)
				if ch != null and not ch.fighters.is_empty():
					var gu: GunnerAI = _desk_gunners.get(gst, null) as GunnerAI
					if gu == null:
						gu = GunnerAI.new(hash(String(gst)) + 29)
						_desk_gunners[gst] = gu
					gu.step(dt, w, _aircraft, ch.fighters)
					shooting = gu.firing
		if w.trigger != shooting:
			w.trigger = shooting


## Osunięcie postaci: nieprzytomny (rana, niedotlenienie) albo zabity
## członek załogi tego stanowiska (CrewOxygen) pochyla się bezwładnie.
func _slump_for(st: StringName) -> float:
	if _aircraft == null or _aircraft.fm == null or _aircraft.fm.oxygen == null:
		return 0.0
	var c: CrewOxygen = _aircraft.fm.oxygen.member(PlayerEquipment.OXY_STATION.get(String(st), &""))
	if c == null or c.conscious:
		return 0.0
	return SLUMP_DEAD if c.dead else SLUMP_UNCONSCIOUS


func _connect_fx() -> void:
	var fw: FxWorld = FxWorld.of(self)
	if fw == null:
		return
	fw.flak_detonated.connect(func(pos: Vector3, scale: float) -> void: _on_blast(pos, scale, true))
	fw.explosion.connect(func(pos: Vector3, _kind: StringName, scale: float) -> void: _on_blast(pos, scale, true))
	fw.shake.connect(func(pos: Vector3, strength: float) -> void: _on_blast(pos, strength, false))
	_fx_connected = true


## Wybuch (świat): każda figura dostaje wstrząs, a przy błysku też powód,
## żeby spojrzeć (i wycelować) w jego stronę.
func _on_blast(global_pos: Vector3, strength: float, visible_flash: bool) -> void:
	var root: Node3D = get_parent() as Node3D
	if root == null or not root.is_inside_tree():
		return
	var local: Vector3 = root.global_transform.affine_inverse() * global_pos
	for st: StringName in _life:
		(_life[st] as Life).blast(local, strength, visible_flash, _t)


## Ruch jednej figury. Węzły: fig (położenie na stanowisku) -> Body
## (przechył stojących na sprężynie wokół stóp) -> szkielet R83 (kości
## Neck/Head: spojrzenie, Spine: przechył siedzących, skręt tułowia za
## wzrokiem i oddech). Figura bez szkieletu (stare R79): głowa jako osobny
## węzeł Head z siatkami głowy, przechył całego Body.
class Life:
	extends RefCounted

	## Części głowy (obracają się na karku); wąż tlenowy zostaje na ciele.
	## Tylko dla figur bez szkieletu.
	const HEAD_PARTS: PackedStringArray = ["Glowa", "Nos", "Pilotka", "Szwy_pilotki", "Muszle_sluchawek",
			"Sluchawki", "Ramki_gogli", "Obwodki", "Szkla", "Pasek_gogli", "Uprzaz_maski", "Mostek_gogli",
			"Maska_tlenowa", "Gniazdo_weza"]
	const YAW_MAX: float = 1.0       # ±57°
	const PITCH_UP: float = 0.45
	const PITCH_DOWN: float = 0.6
	## Sprężyna przechyłu ciała: częstość [rad/s] i tłumienie (ułamek krytycznego).
	const LEAN_W: float = 7.0
	const LEAN_ZETA: float = 0.55
	const LEAN_MAX: float = 0.22
	## Ile g bocznego daje przechyłu [rad na 1 g].
	const LEAN_PER_G: float = 0.35
	## Szkielet: podział spojrzenia między tułów, kark i głowę (suma 1).
	const LOOK_SPINE: float = 0.2
	const LOOK_NECK: float = 0.3
	const LOOK_HEAD: float = 0.5
	## Pochylenie przy karabinie (set_crouch, s = 1) [rad].
	const CROUCH_HIP: float = 1.0      # 57°
	const CROUCH_KNEE: float = 0.9     # 52°
	## Uchwyty karabinu względem oka przy celowniku [m]: przed okiem, niżej,
	## w bok co pół rozstawu.
	const GRIP_AHEAD: float = 0.3
	const GRIP_DOWN: float = 0.17
	const GRIP_HALF: float = 0.1

	var fig: Node3D
	var station: StringName
	var weapon: CrewWeapon
	var body: Node3D
	## Bez szkieletu: węzeł z siatkami głowy. Ze szkieletem: znacznik karku
	## (pusty węzeł w położeniu kości Head) do kierowania wzroku.
	var head: Node3D
	var skeleton: Skeleton3D
	var _bone_head: int = -1
	var _bone_neck: int = -1
	var _bone_spine: int = -1
	## Kość -> stała poza stanowiska (Basis względem spoczynku), z set_crouch.
	var _base: Dictionary = {}
	## Ręce na uchwytach karabinu ruchomego (po set_crouch).
	var hands_on_gun: bool = false
	## Siedzący (kula, piloci, stoliki): przechył samego tułowia (Spine),
	## nogi zostają na miejscu; stojący: całe ciało wokół stóp.
	var _seated: bool = false
	var _pivot: Vector3
	var _rng: RandomNumberGenerator = RandomNumberGenerator.new()
	var _pilot: bool
	## Głowa: bieżące i docelowe kąty (yaw, pitch) względem twarzy figury.
	var _look: Vector2 = Vector2.ZERO
	var _look_target: Vector2 = Vector2.ZERO
	var _next_glance: float = 0.0
	## Cel w układzie samolotu (wybuch), ważny do _focus_until.
	var _focus: Vector3 = Vector3(NAN, NAN, NAN)
	var _focus_from: float = 0.0
	var _focus_until: float = -1.0
	var _player_until: float = -1.0
	var _player_cool: float = 0.0
	## Przechył ciała (x = w bok, y = w przód) i jego prędkość.
	var _lean: Vector2 = Vector2.ZERO
	var _lean_v: Vector2 = Vector2.ZERO
	var _breath_phase: float = 0.0
	## Broń: kierunek spoczynkowy (układ rodzica broni) i faza przeszukiwania.
	var _rest_dir: Vector3 = Vector3.ZERO
	var _scan_phase: float = 0.0
	var _base_y: float = NAN
	## Osunięcie (CrewFigures._slump_for): 0 = sprawny.
	var slump: float = 0.0
	## Strzelec AI do myśliwców (GunnerAI); engaged = broń prowadzi on.
	var gunner: GunnerAI
	var engaged: bool = false

	func _init(p_fig: Node3D, p_station: StringName, pilot: bool) -> void:
		fig = p_fig
		station = p_station
		_pilot = pilot
		_rng.seed = hash(String(station))
		_breath_phase = _rng.randf() * TAU
		_scan_phase = _rng.randf() * TAU
		_next_glance = _rng.randf_range(0.5, 3.0)
		var top: float = float(fig.get_meta(&"top", 1.7))
		_seated = top < 1.5
		body = Node3D.new()
		body.name = "Body"
		var parts: Array[Node] = fig.get_children()
		fig.add_child(body)
		for n: Node in parts:
			n.reparent(body, false)
		var found: Array[Node] = fig.find_children("*", "Skeleton3D", true, false)
		if not found.is_empty():
			skeleton = found[0] as Skeleton3D
		head = Node3D.new()
		head.name = "Head"
		body.add_child(head)
		if skeleton != null:
			_bone_head = skeleton.find_bone("Head")
			_bone_neck = skeleton.find_bone("Neck")
			_bone_spine = skeleton.find_bone("Spine")
		if _bone_head >= 0:
			# Znacznik karku w układzie Body (szkielet w spoczynku = poza stanowiska).
			var rest: Transform3D = _skeleton_in_body() * skeleton.get_bone_global_rest(_bone_head)
			head.position = rest.origin
			_pivot = Vector3.ZERO
			return
		skeleton = null
		# Kark: pod tyłem czaszki, na dole siatki głowy.
		var g: MeshInstance3D = fig.find_child("Glowa", true, false) as MeshInstance3D
		var box: AABB = CrewFigures._local_box(fig, g) if g != null else AABB(Vector3(-0.1, 1.1, -0.1), Vector3(0.2, 0.2, 0.2))
		head.position = Vector3(box.get_center().x, box.position.y + 0.03, box.get_center().z - 0.03)
		for nm: String in HEAD_PARTS:
			for mi: Node in body.find_children(nm, "MeshInstance3D", true, false):
				mi.reparent(head, true)
		# Przechył ciała: siedzący wokół miednicy, stojący i klęczący wokół stóp.
		_pivot = Vector3(0.0, 0.45 if _seated else 0.0, 0.0)

	func _skeleton_in_body() -> Transform3D:
		var t: Transform3D = Transform3D.IDENTITY
		var n: Node = skeleton
		while n != null and n != body:
			t = (n as Node3D).transform * t
			n = n.get_parent()
		return t

	## Obrót kości względem jej spoczynku (spoczynek = poza ze stanowiska)
	## i stałej pozy stanowiska (_base, np. pochylenie przy karabinie).
	func _pose_bone(bone: int, rot: Basis) -> void:
		if bone < 0:
			return
		var rest: Basis = skeleton.get_bone_rest(bone).basis
		var base: Basis = _base.get(bone, Basis.IDENTITY)
		skeleton.set_bone_pose_rotation(bone, (rest * base * rot).get_rotation_quaternion())

	## Pochylenie przy nisko zawieszonym karabinie: s = 0 (poza z pliku) ..
	## 1 (CROUCH_HIP w biodrach, CROUCH_KNEE w kolanach). Głowa wraca prawie
	## do poziomu (patrzy przez celownik), stopy zostają płasko na podłodze.
	## Zwraca oko figury (układ figury) po pochyleniu.
	func set_crouch(s: float) -> Vector3:
		var eye_rest: Vector3 = fig.get_meta(&"eye_rest", fig.get_meta(&"eye"))
		fig.set_meta(&"eye_rest", eye_rest)
		if skeleton == null:
			return eye_rest
		var a: float = CROUCH_KNEE * s
		var b: float = CROUCH_HIP * s
		_base.clear()
		_base[skeleton.find_bone("Hips")] = Basis(Vector3.RIGHT, b)
		for side: String in [".L", ".R"]:
			_base[skeleton.find_bone("Thigh" + side)] = Basis(Vector3.RIGHT, -(b + a))
			_base[skeleton.find_bone("Shin" + side)] = Basis(Vector3.RIGHT, 2.0 * a)
			_base[skeleton.find_bone("Foot" + side)] = Basis(Vector3.RIGHT, -a)
		_base[_bone_neck] = Basis(Vector3.RIGHT, -b * 0.85)
		var hips: int = skeleton.find_bone("Hips")
		skeleton.set_bone_pose_position(hips, skeleton.get_bone_rest(hips).origin)
		for bone: int in _base:
			_pose_bone(bone, Basis.IDENTITY)
		for bone: int in [_bone_head, _bone_spine]:
			_pose_bone(bone, Basis.IDENTITY)
		skeleton.force_update_all_bone_transforms()
		# Stopy z powrotem na podłogę: miednica w dół o tyle, o ile uniosły się stopy.
		var rise: float = INF
		for side: String in [".L", ".R"]:
			var f: int = skeleton.find_bone("Foot" + side)
			rise = minf(rise, skeleton.get_bone_global_pose(f).origin.y - skeleton.get_bone_global_rest(f).origin.y)
		skeleton.set_bone_pose_position(hips, skeleton.get_bone_rest(hips).origin - Vector3(0.0, rise, 0.0))
		skeleton.force_update_all_bone_transforms()
		var sk: Transform3D = _skeleton_in_body()
		var h: Transform3D = skeleton.get_bone_global_pose(_bone_head) * skeleton.get_bone_global_rest(_bone_head).affine_inverse()
		var eye: Vector3 = sk * (h * (sk.affine_inverse() * eye_rest))
		head.position = sk * skeleton.get_bone_global_pose(_bone_head).origin
		var top_rest: float = fig.get_meta(&"top_rest", fig.get_meta(&"top"))
		fig.set_meta(&"top_rest", top_rest)
		fig.set_meta(&"top", top_rest + (eye.y - eye_rest.y))
		return eye

	## Ręce na uchwytach karabinu: ramię obrócone tak, żeby dłoń trafiła
	## w uchwyt (łokieć jak w pozie z pliku). `grip`: środek uchwytów,
	## `side`: wektor w prawo karabinu, oba w układzie samolotu (rodzica figur).
	func _hands_on_gun(grip: Vector3, side: Vector3) -> void:
		if skeleton == null:
			return
		skeleton.force_update_all_bone_transforms()
		var to_sk: Transform3D = (fig.transform * body.transform * _skeleton_in_body()).affine_inverse()
		for k: int in 2:
			var sfx: String = ".L" if k == 0 else ".R"
			var upper: int = skeleton.find_bone("UpperArm" + sfx)
			var hand: int = skeleton.find_bone("Hand" + sfx)
			if upper < 0 or hand < 0:
				continue
			var target: Vector3 = to_sk * (grip + side * (-GRIP_HALF if k == 0 else GRIP_HALF))
			skeleton.set_bone_pose_rotation(upper, skeleton.get_bone_rest(upper).basis.get_rotation_quaternion())
			skeleton.force_update_all_bone_transforms()
			var sh: Vector3 = skeleton.get_bone_global_pose(upper).origin
			var cur: Vector3 = skeleton.get_bone_global_pose(hand).origin - sh
			var want: Vector3 = target - sh
			if cur.length_squared() < 1e-6 or want.length_squared() < 1e-6:
				continue
			var q: Basis = Basis(Quaternion(cur.normalized(), want.normalized()))
			var parent_b: Basis = skeleton.get_bone_global_pose(skeleton.get_bone_parent(upper)).basis.orthonormalized()
			var local: Basis = parent_b.inverse() * q * parent_b * skeleton.get_bone_rest(upper).basis
			skeleton.set_bone_pose_rotation(upper, local.get_rotation_quaternion())

	## Kierunek twarzy (+Z figury) głowy w układzie figury: do testów i FX.
	func face_dir() -> Vector3:
		if skeleton != null:
			var g: Transform3D = body.transform * _skeleton_in_body() * skeleton.get_bone_global_pose(_bone_head)
			return g.basis.z.normalized()
		return (body.transform.basis * head.basis.z).normalized()

	## Kierunek "w górę" tułowia w układzie figury (przechył).
	func torso_up() -> Vector3:
		if skeleton != null and _bone_spine >= 0:
			var g: Transform3D = body.transform * _skeleton_in_body() * skeleton.get_bone_global_pose(_bone_spine)
			var r: Transform3D = _skeleton_in_body() * skeleton.get_bone_global_rest(_bone_spine)
			return (g.basis * (r.basis.inverse() * Vector3.UP)).normalized()
		return body.basis.y.normalized()

	func update(dt: float, t: float, to_air: Transform3D, g_eff: Vector3, player_eye: Vector3, gun_ai: bool) -> void:
		if weapon != null and gun_ai and not engaged:
			_drive_weapon(t)
		if weapon is FlexibleGun:
			_follow_gun(weapon as FlexibleGun)
			to_air = _to_air_after_follow(to_air)
		var inv: Basis = to_air.basis.orthonormalized().inverse()
		_update_head(dt, t, to_air, inv, player_eye)
		_update_body(dt, t, inv * g_eff)
		if hands_on_gun and weapon is FlexibleGun:
			var g: FlexibleGun = weapon as FlexibleGun
			var d: Vector3 = g.barrel_direction().normalized()
			var right: Vector3 = d.cross(Vector3.UP).normalized()
			_hands_on_gun(g.sight_eye_point() + d * GRIP_AHEAD + Vector3.DOWN * GRIP_DOWN, right)

	# Głowa --------------------------------------------------------------

	func _update_head(dt: float, t: float, to_air: Transform3D, inv: Basis, player_eye: Vector3) -> void:
		var neck: Vector3 = to_air * (body.transform * head.position)
		var target: Vector2 = _look_target
		if t < _focus_until and t >= _focus_from:
			target = _angles(inv * (_focus - neck))
		elif t < _player_until and not is_nan(player_eye.x):
			target = _angles(inv * (player_eye - neck))
		else:
			if not is_nan(player_eye.x) and t > _player_cool and neck.distance_to(player_eye) < 2.4:
				var a: Vector2 = _angles(inv * (player_eye - neck))
				if absf(a.x) < 1.7 and _rng.randf() < 0.6:
					_player_until = t + _rng.randf_range(1.2, 3.5)
				_player_cool = t + _rng.randf_range(4.0, 9.0)
			if t >= _next_glance:
				_pick_glance()
				_next_glance = t + _rng.randf_range(1.2, 4.5)
			target = _look_target
		if slump > 0.0:
			target = Vector2(0.0, -PITCH_DOWN)
		target = Vector2(clampf(target.x, -YAW_MAX, YAW_MAX), clampf(target.y, -PITCH_DOWN, PITCH_UP))
		# Szybki obrót oczu i głowy (sakkada), potem dociąganie.
		_look = _look.lerp(target, 1.0 - exp(-9.0 * dt))
		var breath: float = 0.012 * sin(t * 1.4 + _breath_phase)
		if skeleton == null:
			head.basis = Basis(Vector3.UP, _look.x) * Basis(Vector3.RIGHT, -(_look.y + breath))
			return
		# Spojrzenie rozłożone na kark i głowę; tułów dokłada skręt (w _update_body).
		_pose_bone(_bone_neck, Basis(Vector3.UP, _look.x * LOOK_NECK) * Basis(Vector3.RIGHT, -_look.y * LOOK_NECK))
		_pose_bone(_bone_head, Basis(Vector3.UP, _look.x * LOOK_HEAD) * Basis(Vector3.RIGHT, -(_look.y + breath) * LOOK_HEAD))

	## Kąty (yaw, pitch) kierunku w układzie figury (twarz +Z).
	static func _angles(d: Vector3) -> Vector2:
		if d.length_squared() < 1e-6:
			return Vector2.ZERO
		return Vector2(atan2(d.x, d.z), atan2(d.y, Vector2(d.x, d.z).length()))

	## Zerknięcie: piloci na tablicę, do przodu i na drugiego pilota,
	## strzelcy po niebie wzdłuż broni, reszta po stanowisku.
	func _pick_glance() -> void:
		var r: float = _rng.randf()
		if _pilot:
			if r < 0.45:
				_look_target = Vector2(_rng.randf_range(-0.15, 0.15), _rng.randf_range(-0.05, 0.08))
			elif r < 0.75:
				_look_target = Vector2(_rng.randf_range(-0.35, 0.35), -_rng.randf_range(0.3, 0.5))
			else:
				var side: float = -1.0 if station == &"pilot" else 1.0
				_look_target = Vector2(side * _rng.randf_range(0.6, 1.0), _rng.randf_range(-0.15, 0.1))
		elif weapon != null:
			_look_target = Vector2(_rng.randf_range(-0.5, 0.5), _rng.randf_range(-0.15, 0.3))
		else:
			_look_target = Vector2(_rng.randf_range(-0.8, 0.8), _rng.randf_range(-0.45, 0.2))

	## Błysk lub wstrząs w układzie samolotu.
	func blast(local: Vector3, strength: float, flash: bool, t: float) -> void:
		var here: Vector3 = fig.position
		var dist: float = maxf(here.distance_to(local), 5.0)
		var k: float = clampf(strength * 60.0 / dist, 0.0, 1.0)
		var dir: Vector2 = Vector2(_rng.randf_range(-1.0, 1.0), _rng.randf_range(-1.0, 1.0)).normalized()
		_lean_v += dir * k * 1.6
		if flash and dist < 900.0:
			_focus = local
			_focus_from = t + _rng.randf_range(0.12, 0.35)
			_focus_until = _focus_from + _rng.randf_range(1.5, 3.0)

	# Ciało --------------------------------------------------------------

	func _update_body(dt: float, t: float, g_local: Vector3) -> void:
		var down: float = maxf(-g_local.y, 1.0)
		var target: Vector2 = Vector2(g_local.x, g_local.z) / down * LEAN_PER_G
		target += Vector2(0.0, 0.01 * sin(t * 1.4 + _breath_phase))
		target = target.limit_length(LEAN_MAX)
		if slump > 0.0:
			# Bezwładny tułów do przodu (twarz +Z figury), bez oddechu.
			target = Vector2(0.05, slump)
		# Sprężyna-tłumik, kroki po 1/120 s (stabilnie przy niskim FPS).
		var left: float = dt
		while left > 0.0:
			var h: float = minf(left, 1.0 / 120.0)
			var acc: Vector2 = (target - _lean) * LEAN_W * LEAN_W - _lean_v * 2.0 * LEAN_ZETA * LEAN_W
			_lean_v += acc * h
			_lean += _lean_v * h
			left -= h
		_lean = _lean.limit_length(maxf(LEAN_MAX * 1.5, slump))
		var up: Vector3 = Vector3(_lean.x, 1.0, _lean.y).normalized()
		var rot: Basis = Basis(Quaternion(Vector3.UP, up))
		if skeleton == null:
			body.transform = Transform3D(rot, _pivot - rot * _pivot)
			return
		# Tułów: skręt za wzrokiem, oddech (klatka), u siedzących cały przechył.
		var breath: float = 0.015 * sin(t * 1.4 + _breath_phase)
		var turn: Basis = Basis(Vector3.UP, _look.x * LOOK_SPINE) * Basis(Vector3.RIGHT, -(_look.y * LOOK_SPINE + breath))
		if _seated:
			_pose_bone(_bone_spine, rot * turn)
		else:
			body.transform = Transform3D(rot, _pivot - rot * _pivot)
			_pose_bone(_bone_spine, turn)

	# Broń ---------------------------------------------------------------

	## Strzelec AI: powolne przeszukiwanie sektora (ósemka), po błysku
	## flaku broń w jego stronę.
	func _drive_weapon(t: float) -> void:
		if _rest_dir == Vector3.ZERO:
			_rest_dir = weapon.barrel_direction().normalized()
		if t < _focus_until and t >= _focus_from and not is_nan(_focus.x):
			# _focus i broń w układzie kadłuba (rodzic karabinów i wieżyczek).
			weapon.aim_direction(_focus - weapon.position)
			return
		var yaw: float
		var pitch: float
		if weapon is PoweredTurret and station == &"top_turret":
			yaw = t * 0.12 + _scan_phase
			pitch = 0.25 + 0.2 * sin(t * 0.21 + _scan_phase)
		else:
			yaw = 0.45 * sin(t * 0.17 + _scan_phase)
			pitch = 0.18 * sin(t * 0.29 + 2.0 * _scan_phase) + (-0.35 if station == &"ball_turret" else 0.05)
		var flat: Vector3 = Vector3(_rest_dir.x, 0.0, _rest_dir.z)
		if flat.length_squared() < 1e-4:
			flat = Vector3.FORWARD
		var d: Vector3 = Basis(Vector3.UP, yaw) * flat.normalized()
		weapon.aim_direction(d * cos(pitch) + Vector3.UP * sin(pitch))

	## Strzelec karabinu ruchomego obraca się z bronią: oko przy celowniku,
	## twarz wzdłuż lufy (w poziomie); wysokość i skala jak po ustawieniu.
	func _follow_gun(g: FlexibleGun) -> void:
		var d: Vector3 = g.barrel_direction()
		var yaw: float = atan2(-d.x, -d.z)
		var k: float = fig.basis.get_scale().x
		var b: Basis = Basis(Vector3.UP, yaw + PI).scaled(Vector3.ONE * k)
		var eye: Vector3 = fig.get_meta(&"eye")
		var sight: Vector3 = g.sight_eye_point()
		var o: Vector3 = sight - b * eye
		fig.transform = Transform3D(b, Vector3(o.x, fig.position.y, o.z))

	func _to_air_after_follow(_old: Transform3D) -> Transform3D:
		return fig.transform
