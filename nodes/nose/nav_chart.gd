## Mapa nawigacyjna na stole nawigatora (kadłub R75): arkusz z mapą trasy
## i dziennikiem nawigatora, rysowany na żywo (SubViewport) z planu lotu.
## Obsługa celownikiem jak przyciski (na stojąco albo siedząc):
##   LPM na punkcie zwrotnym — chwyć i przesuń wzrokiem, LPM puszcza,
##   PPM na odcinku — nowy punkt zwrotny, PPM na punkcie zwrotnym — usuń,
##   kółko na punkcie zwrotnym — wysokość ±1000 ft,
##   PPM na pustej mapie — namiar: samolot jest tutaj (pozycja zliczeniowa od nowa).
## Punkty z odprawy (baza, zbiórka, IP, cel, punkt zborny) są stałe.
## Układ samolotu: -Z do przodu, +X w prawo. Nawigator w R75 siedzi przed
## stołem twarzą do tyłu, więc górna krawędź arkusza (północ) jest od strony
## ogona (+Z), a prawa krawędź od lewej burty (-X).
class_name NavChart
extends Node3D

## Arkusz leży na papierze stołu nawigatora z modelu R75 (blat y -0.071).
const CENTER: Vector3 = Vector3(-0.695, -0.0695, -4.273)
const SIZE: Vector2 = Vector2(0.49, 0.45)
const TEX: Vector2i = Vector2i(2048, 1880)
## Wysokość części mapowej arkusza [px]; niżej dziennik.
const MAP_H: int = 1180
const PICK_REACH_M: float = 1.9
## Promienie trafienia na arkuszu [px].
const HIT_WP_PX: float = 26.0
const HIT_LEG_PX: float = 14.0
## Rekwizyty z modelu, które leżałyby na mapie (zastępuje je rysunek).
const HIDDEN_PROPS: PackedStringArray = ["B17F_plotter", "R46_Cyrkiel", "R46_Linijka", "R46_Olowek"]

enum Hit { NONE, MAP, WAYPOINT, LEG, LOG_ROW, ORDER, AUTO, FUEL }
## Zamówienie paliwa kółkiem na nagłówku dziennika [gal na ząbek].
const FUEL_STEP_GAL: float = 50.0
## Ramka prowadzenia (prawy dolny róg mapy) i jej przyciski (N4).
const GUIDE_BOX: Rect2 = Rect2(TEX.x - 600, MAP_H - 380, 580, 300)
const ORDER_BTN: Rect2 = Rect2(TEX.x - 588, MAP_H - 140, 270, 50)
const AUTO_BTN: Rect2 = Rect2(TEX.x - 304, MAP_H - 140, 272, 50)

var plan: FlightPlan
## Pozycja zliczeniowa nawigatora (rysowana na mapie, namiar PPM).
var dr: DeadReckoning
## Samolot (polecenia dla pilota); null w testach samej mapy.
var ship: AircraftNode
var viewport: SubViewport
var canvas: ChartCanvas
var sheet: MeshInstance3D
## Wskazanie celownikiem: punkt arkusza [px] lub (-1, -1).
var hover_px: Vector2 = Vector2(-1.0, -1.0)
var hit: Hit = Hit.NONE
var hit_index: int = -1
## Przeciągany punkt trasy (-1 = brak).
var dragging: int = -1


static func build(parent: Node3D, p_plan: FlightPlan) -> NavChart:
	var c: NavChart = NavChart.new()
	c.name = "NavChart"
	c.plan = p_plan
	parent.add_child(c)
	c._build()
	return c


func _build() -> void:
	viewport = SubViewport.new()
	viewport.name = "ChartViewport"
	viewport.size = TEX
	viewport.disable_3d = true
	viewport.transparent_bg = false
	viewport.render_target_update_mode = SubViewport.UPDATE_ONCE
	add_child(viewport)
	canvas = ChartCanvas.new()
	canvas.chart = self
	canvas.size = Vector2(TEX)
	viewport.add_child(canvas)
	sheet = MeshInstance3D.new()
	sheet.name = "ChartSheet"
	var q: PlaneMesh = PlaneMesh.new()
	q.size = SIZE
	sheet.mesh = q
	var m: StandardMaterial3D = StandardMaterial3D.new()
	m.albedo_texture = viewport.get_texture()
	m.roughness = 0.92
	m.texture_filter = BaseMaterial3D.TEXTURE_FILTER_LINEAR
	sheet.material_override = m
	# PlaneMesh: u wzdłuż +X, v wzdłuż +Z; obrót o 180° = czytelnie z fotela.
	sheet.transform = Transform3D(Basis(Vector3.UP, PI), CENTER)
	add_child(sheet)
	plan.changed.connect(redraw)
	redraw()


## Rekwizyty leżące na papierze stołu chowamy (mapa jest teraz żywa).
static func hide_props(root: Node) -> void:
	for n: Node in root.find_children("*", "Node3D", true, false):
		for p: String in HIDDEN_PROPS:
			if String(n.name).contains(p):
				(n as Node3D).visible = false


func redraw() -> void:
	if canvas == null:
		return
	canvas.queue_redraw()
	viewport.render_target_update_mode = SubViewport.UPDATE_ONCE


# --- geometria arkusza ----------------------------------------------------------

## Promień z oka (układ samolotu) na arkusz: punkt w pikselach albo (-1, -1).
func pick(origin: Vector3, dir: Vector3) -> Vector2:
	if absf(dir.y) < 1e-4:
		return Vector2(-1.0, -1.0)
	var t: float = (CENTER.y - origin.y) / dir.y
	if t <= 0.0 or t > PICK_REACH_M:
		return Vector2(-1.0, -1.0)
	var p: Vector3 = origin + dir * t
	var u: float = (CENTER.x + 0.5 * SIZE.x - p.x) / SIZE.x
	var v: float = (CENTER.z + 0.5 * SIZE.y - p.z) / SIZE.y
	if u < 0.0 or u > 1.0 or v < 0.0 or v > 1.0:
		return Vector2(-1.0, -1.0)
	return Vector2(u * TEX.x, v * TEX.y)


## Punkt arkusza [px] -> punkt w układzie samolotu (do testów i zrzutów).
static func sheet_point(px: Vector2) -> Vector3:
	return Vector3(CENTER.x + 0.5 * SIZE.x - px.x / TEX.x * SIZE.x, CENTER.y, CENTER.z + 0.5 * SIZE.y - px.y / TEX.y * SIZE.y)


func map_to_px(p: Vector2) -> Vector2:
	var mn: Vector2 = plan.mission.map_min
	var mx: Vector2 = plan.mission.map_max
	return Vector2((p.x - mn.x) / (mx.x - mn.x) * TEX.x, (mx.y - p.y) / (mx.y - mn.y) * MAP_H)


func px_to_map(px: Vector2) -> Vector2:
	var mn: Vector2 = plan.mission.map_min
	var mx: Vector2 = plan.mission.map_max
	return Vector2(mn.x + px.x / TEX.x * (mx.x - mn.x), mx.y - px.y / MAP_H * (mx.y - mn.y))


func on_map(px: Vector2) -> bool:
	return px.x >= 0.0 and px.y >= 0.0 and px.y < MAP_H


# --- wskazywanie i edycja -------------------------------------------------------

## Celownik na arkuszu (px; (-1, -1) = poza). Przeciągany punkt idzie za nim.
func set_hover(px: Vector2) -> void:
	var prev: Array = [hit, hit_index, hover_px]
	hover_px = px
	if dragging >= 0:
		if on_map(px):
			plan.move(dragging, px_to_map(px))
		hit = Hit.WAYPOINT
		hit_index = dragging
		return
	hit = Hit.NONE
	hit_index = -1
	if px.x < 0.0:
		pass
	elif ship != null and dr != null and ORDER_BTN.has_point(px):
		hit = Hit.ORDER
	elif ship != null and dr != null and AUTO_BTN.has_point(px):
		hit = Hit.AUTO
	elif on_map(px):
		hit = Hit.MAP
		var best: float = HIT_WP_PX
		for i: int in plan.waypoints.size():
			var d: float = map_to_px(plan.waypoints[i].position).distance_to(px)
			# Baza i powrót do bazy są w tym samym miejscu: wybierz pierwszy.
			if d < best - 0.01:
				best = d
				hit = Hit.WAYPOINT
				hit_index = i
		if hit == Hit.MAP:
			for i: int in plan.waypoints.size() - 1:
				var a: Vector2 = map_to_px(plan.waypoints[i].position)
				var b: Vector2 = map_to_px(plan.waypoints[i + 1].position)
				if NavMath.point_segment_distance(px, a, b) < HIT_LEG_PX:
					hit = Hit.LEG
					hit_index = i
					break
	elif px.y < MAP_H + 64.0:
		hit = Hit.FUEL
	else:
		var row: int = canvas.log_row_at(px)
		if row >= 0 and row < plan.legs.size():
			hit = Hit.LOG_ROW
			hit_index = row
	if prev[0] != hit or prev[1] != hit_index:
		redraw()


## LPM wciśnięty: chwyta punkt zwrotny. true = obsłużone przez mapę.
func press_primary() -> bool:
	if hit == Hit.ORDER:
		ship.give_nav_order()
		redraw()
		return true
	if hit == Hit.AUTO:
		ship.set_nav_auto(not ship.nav_auto)
		redraw()
		return true
	if hit == Hit.WAYPOINT and plan.can_move(hit_index):
		dragging = hit_index
		redraw()
		return true
	return hit != Hit.NONE


func release_primary() -> bool:
	if dragging < 0:
		return false
	dragging = -1
	redraw()
	return true


## PPM: nowy punkt zwrotny na odcinku albo usunięcie punktu zwrotnego.
func press_secondary() -> bool:
	if dragging >= 0:
		return true
	if hit == Hit.LEG:
		var i: int = plan.insert(hit_index, px_to_map(hover_px))
		if i >= 0:
			hit = Hit.WAYPOINT
			hit_index = i
		return true
	if hit == Hit.WAYPOINT:
		if plan.remove(hit_index):
			hit = Hit.MAP
			hit_index = -1
		return true
	if hit == Hit.MAP and dr != null:
		dr.fix(px_to_map(hover_px))
		plan.update_progress(dr.position)
		redraw()
		return true
	return hit != Hit.NONE


## Kółko: wysokość punktu zwrotnego (±1000 ft).
func wheel(steps: int) -> bool:
	if hit == Hit.FUEL:
		if ship != null:
			ship.order_fuel(plan.fuel_on_board_gal + steps * FUEL_STEP_GAL)
		return true
	if hit == Hit.WAYPOINT and dragging < 0 and plan.change_hold(hit_index, steps):
		return true
	var i: int = dragging if dragging >= 0 else (hit_index if hit == Hit.WAYPOINT else -1)
	if i < 0:
		return hit != Hit.NONE
	plan.change_altitude(i, steps)
	return true


func is_interactive() -> bool:
	return hit == Hit.WAYPOINT or hit == Hit.LEG or hit == Hit.LOG_ROW or hit == Hit.ORDER or hit == Hit.AUTO or (hit == Hit.FUEL and ship != null and ship.can_order_fuel())


## Podpowiedź pod celownikiem.
func hint_text() -> String:
	match hit:
		Hit.ORDER:
			return "LPM: podaj pilotowi kurs i wysokość do punktu (autopilot przejmie)"
		Hit.AUTO:
			return "LPM: prowadzenie ciągłe %s (kurs co %.0f s z pozycji zliczeniowej)" % [
				"wyłącz" if ship.nav_auto else "włącz", AircraftNode.NAV_AUTO_S]
		Hit.FUEL:
			var f: String = "Paliwo na pokładzie %.0f gal" % plan.fuel_on_board_gal
			if ship != null and ship.can_order_fuel():
				return f + "\nkółko: zamów paliwo (±%.0f gal)" % FUEL_STEP_GAL
			return f + "\npaliwo zamawia się przed startem, na ziemi"
		Hit.WAYPOINT:
			var w: WaypointData = plan.waypoints[hit_index]
			var s: String = "%s   %s ft" % [plan.label(hit_index), _ft(w.altitude_ft)]
			if w.kind == WaypointData.Kind.ASSEMBLY:
				return s + "   krążenie %.0f min\nkółko: krążenie ±%.0f min (ustawia czas nad celem)\n%s" % [
					w.hold_min, FlightPlan.HOLD_STEP_MIN, plan.tot_text()]
			if hit_index > 0:
				var l: FlightPlan.Leg = plan.legs[hit_index - 1]
				s += "   nad punktem %s, zostaje %.0f gal" % [plan.clock(l.eta_min), l.fuel_left_gal]
			if dragging >= 0:
				return s + "\nprzesuwasz — LPM puść, kółko: wysokość"
			if plan.can_remove(hit_index):
				return s + "\nLPM: przesuń   kółko: wysokość   PPM: usuń punkt"
			if plan.can_move(hit_index):
				return s + "\nLPM: przesuń   kółko: wysokość"
			return s + "\npunkt z odprawy (stały)"
		Hit.LEG, Hit.LOG_ROW:
			var l2: FlightPlan.Leg = plan.legs[hit_index]
			var s2: String = "%s → %s: kurs geogr. %03.0f°, kurs do utrzymania %03.0f°, %.0f mi, %s, %.0f gal" % [
				plan.label(l2.from), plan.label(l2.to), l2.course, l2.heading, l2.distance_mi, NavMath.hm(l2.minutes), l2.fuel_gal]
			if l2.flak_mi > 0.5:
				s2 += "\nprzez flak: %.0f mi" % l2.flak_mi
			if hit == Hit.LEG and plan.waypoints[l2.from].kind != WaypointData.Kind.IP:
				s2 += "\nPPM: dodaj punkt zwrotny"
			return s2
		Hit.MAP:
			var p: Vector2 = px_to_map(hover_px)
			for f: MapFeatureData in plan.mission.features:
				if f.kind == MapFeatureData.Kind.FLAK and p.distance_to(f.position) < f.radius_mi:
					return "Flak: %s" % f.title
			var t: String = "Mapa: %s" % plan.mission.title
			for f2: MapFeatureData in plan.mission.features:
				if f2.kind == MapFeatureData.Kind.TOWN and p.distance_to(f2.position) < 4.0:
					t = "Mapa: %s" % f2.title
			if dr != null:
				t += "\nPPM: namiar — samolot jest tutaj"
			return t
	return ""


static func _ft(v: float) -> String:
	var n: int = roundi(v)
	return "%d %03d" % [n / 1000, n % 1000] if n >= 1000 else str(n)


# --- rysunek arkusza ------------------------------------------------------------

## Arkusz: mapa trasy (góra) i dziennik nawigatora (dół).
class ChartCanvas:
	extends Control

	const PAPER: Color = Color(0.93, 0.91, 0.84)
	const SEA: Color = Color(0.74, 0.84, 0.86)
	const LAND: Color = Color(0.9, 0.87, 0.76)
	const LAND_ENEMY: Color = Color(0.88, 0.84, 0.72)
	const COAST: Color = Color(0.22, 0.32, 0.4)
	const GRID: Color = Color(0.45, 0.5, 0.55, 0.35)
	const INK: Color = Color(0.12, 0.11, 0.1)
	const PENCIL: Color = Color(0.2, 0.2, 0.22)
	const RED: Color = Color(0.72, 0.08, 0.06)
	const BLUE: Color = Color(0.1, 0.25, 0.6)
	const HILITE: Color = Color(0.95, 0.62, 0.05)
	const LOG_TOP: int = MAP_H + 70
	const ROW_H_MAX: float = 44.0
	## Kolumny dziennika: nagłówek i lewa krawędź [px].
	const COLS: Array = [["ODCINEK", 30], ["KURS GEO", 560], ["WIATR", 700], ["POPR.", 850], ["KURS", 950],
			["WYS. ft", 1060], ["TAS", 1190], ["GS", 1280], ["MILE", 1370], ["CZAS", 1470], ["ETA", 1580],
			["GAL", 1690], ["ZOSTAJE", 1790], ["FLAK", 1940]]

	var chart: NavChart
	var _font: Font
	var _coast_home: PackedVector2Array
	var _coast_enemy: PackedVector2Array
	var _rivers: Array[PackedVector2Array] = []
	var _forests: Array[PackedVector2Array] = []

	func _ready() -> void:
		_font = ThemeDB.fallback_font
		_build_terrain()

	func _build_terrain() -> void:
		var t: MissionTerrain = MissionTerrain.of(chart.plan.mission)
		_coast_home = _px_line(t.coast_home)
		_coast_enemy = _px_line(t.coast_enemy)
		for r: PackedVector2Array in t.rivers:
			_rivers.append(_px_line(r))
		for f: PackedVector2Array in t.forests:
			_forests.append(_px_line(f))

	func _px_line(pts: PackedVector2Array) -> PackedVector2Array:
		var out: PackedVector2Array = PackedVector2Array()
		for p: Vector2 in pts:
			out.append(chart.map_to_px(p))
		return out

	func _draw() -> void:
		var plan: FlightPlan = chart.plan
		var w: float = size.x
		draw_rect(Rect2(Vector2.ZERO, size), PAPER)
		_draw_terrain(w)
		_draw_grid(w)
		_draw_features(plan)
		_draw_route(plan)
		_draw_dr(plan)
		_draw_result()
		_draw_legend(plan)
		draw_rect(Rect2(4, 4, w - 8, MAP_H - 4), INK, false, 4.0)
		_draw_log(plan)

	# Ląd i morze jako wielokąty od krawędzi arkusza do linii brzegu.
	func _draw_terrain(w: float) -> void:
		draw_rect(Rect2(0, 0, w, MAP_H), SEA)
		var home: PackedVector2Array = _coast_home.duplicate()
		home.append(Vector2(-10, home[home.size() - 1].y))
		home.append(Vector2(-10, home[0].y))
		draw_colored_polygon(home, LAND)
		var enemy: PackedVector2Array = _coast_enemy.duplicate()
		enemy.append(Vector2(w + 10, enemy[enemy.size() - 1].y))
		enemy.append(Vector2(w + 10, enemy[0].y))
		draw_colored_polygon(enemy, LAND_ENEMY)
		for f: PackedVector2Array in _forests:
			draw_colored_polygon(f, Color(0.62, 0.72, 0.5, 0.55))
		for r: PackedVector2Array in _rivers:
			draw_polyline(r, Color(0.3, 0.5, 0.7), 3.0, true)
		draw_polyline(_coast_home, COAST, 4.0, true)
		draw_polyline(_coast_enemy, COAST, 4.0, true)

	func _draw_grid(w: float) -> void:
		var m: MissionData = chart.plan.mission
		var step: float = 50.0
		var e: float = ceilf(m.map_min.x / step) * step
		while e <= m.map_max.x:
			var x: float = chart.map_to_px(Vector2(e, 0.0)).x
			draw_line(Vector2(x, 0), Vector2(x, MAP_H), GRID, 2.0)
			draw_string(_font, Vector2(x + 4, MAP_H - 10), "%d" % e, HORIZONTAL_ALIGNMENT_LEFT, -1, 18, GRID.darkened(0.4))
			e += step
		var n: float = ceilf(m.map_min.y / step) * step
		while n <= m.map_max.y:
			var y: float = chart.map_to_px(Vector2(0.0, n)).y
			draw_line(Vector2(0, y), Vector2(w, y), GRID, 2.0)
			draw_string(_font, Vector2(10, y - 4), "%d" % n, HORIZONTAL_ALIGNMENT_LEFT, -1, 18, GRID.darkened(0.4))
			n += step

	func _draw_features(plan: FlightPlan) -> void:
		var px_per_mi: float = float(TEX.x) / (plan.mission.map_max.x - plan.mission.map_min.x)
		for f: MapFeatureData in plan.mission.features:
			var p: Vector2 = chart.map_to_px(f.position)
			match f.kind:
				MapFeatureData.Kind.FLAK:
					var r: float = f.radius_mi * px_per_mi
					draw_circle(p, r, Color(0.85, 0.1, 0.05, 0.10 + 0.12 * f.strength))
					_dashed_circle(p, r, Color(0.75, 0.08, 0.05, 0.9), 3.0)
					draw_string(_font, p + Vector2(-r * 0.7, -r - 8), "FLAK " + f.title, HORIZONTAL_ALIGNMENT_LEFT, -1, 22, RED)
				MapFeatureData.Kind.TOWN:
					var s: float = 7.0 + 5.0 * f.strength
					draw_rect(Rect2(p - Vector2(s, s), Vector2(2 * s, 2 * s)), INK)
					draw_string(_font, p + Vector2(s + 6, s + 4), f.title, HORIZONTAL_ALIGNMENT_LEFT, -1, 24, INK)
				MapFeatureData.Kind.BEACON:
					draw_circle(p, 6.0, BLUE)
					for k: int in 3:
						draw_arc(p, 14.0 + 9.0 * k, -0.6, 0.6, 8, BLUE, 2.0)
						draw_arc(p, 14.0 + 9.0 * k, PI - 0.6, PI + 0.6, 8, BLUE, 2.0)
					draw_string(_font, p + Vector2(-30, 44), f.title, HORIZONTAL_ALIGNMENT_LEFT, -1, 20, BLUE)
				MapFeatureData.Kind.AIRFIELD:
					draw_arc(p, 16.0, 0.0, TAU, 24, BLUE, 3.0)
					draw_line(p + Vector2(-12, 0), p + Vector2(12, 0), BLUE, 3.0)
					draw_line(p + Vector2(0, -12), p + Vector2(0, 12), BLUE, 3.0)
				MapFeatureData.Kind.FIGHTERS:
					var tri: PackedVector2Array = PackedVector2Array([p + Vector2(0, -16), p + Vector2(14, 10), p + Vector2(-14, 10)])
					draw_colored_polygon(tri, Color(0.75, 0.08, 0.05, 0.85))
					draw_string(_font, p + Vector2(18, 8), f.title, HORIZONTAL_ALIGNMENT_LEFT, -1, 20, RED)

	func _dashed_circle(c: Vector2, r: float, col: Color, width: float) -> void:
		var n: int = maxi(16, int(r / 6.0))
		for k: int in n:
			if k % 2 == 0:
				draw_arc(c, r, TAU * k / n, TAU * (k + 1) / n, 4, col, width)

	func _draw_route(plan: FlightPlan) -> void:
		var hl_leg: int = chart.hit_index if chart.hit == Hit.LEG or chart.hit == Hit.LOG_ROW else -1
		for i: int in plan.waypoints.size() - 1:
			var a: Vector2 = chart.map_to_px(plan.waypoints[i].position)
			var b: Vector2 = chart.map_to_px(plan.waypoints[i + 1].position)
			if a.distance_to(b) < 1.0:
				continue
			var col: Color = HILITE if i == hl_leg else PENCIL
			var bomb_run: bool = plan.waypoints[i].kind == WaypointData.Kind.IP
			draw_line(a, b, RED if bomb_run and i != hl_leg else col, 6.0 if i == hl_leg else 4.0, true)
			# Strzałka kierunku w połowie i opis odcinka wzdłuż linii.
			var mid: Vector2 = a.lerp(b, 0.5)
			var d: Vector2 = (b - a).normalized()
			var nrm: Vector2 = Vector2(-d.y, d.x)
			draw_colored_polygon(PackedVector2Array([mid + d * 14.0, mid - d * 10.0 + nrm * 9.0, mid - d * 10.0 - nrm * 9.0]), col)
			if i < plan.legs.size() and a.distance_to(b) > 140.0:
				var l: FlightPlan.Leg = plan.legs[i]
				var ang: float = d.angle()
				if absf(wrapf(ang, -PI, PI)) > PI * 0.5:
					ang += PI
				draw_set_transform(mid, ang)
				draw_string(_font, Vector2(-90, -14), "%03.0f° %.0f mi" % [l.course, l.distance_mi], HORIZONTAL_ALIGNMENT_CENTER, 180, 22, col)
				draw_set_transform(Vector2.ZERO)
		for i: int in plan.waypoints.size():
			var w: WaypointData = plan.waypoints[i]
			# Powrót do bazy rysuje znak bazy (ten sam punkt).
			if w.kind == WaypointData.Kind.HOME:
				continue
			var p: Vector2 = chart.map_to_px(w.position)
			var col2: Color = RED if w.fixed else PENCIL
			match w.kind:
				WaypointData.Kind.BASE:
					draw_rect(Rect2(p - Vector2(13, 13), Vector2(26, 26)), col2, false, 4.0)
				WaypointData.Kind.ASSEMBLY:
					draw_arc(p, 22.0, 0.0, TAU, 24, col2, 3.0)
					draw_arc(p, 13.0, 0.0, TAU, 20, col2, 3.0)
				WaypointData.Kind.IP:
					draw_polyline(PackedVector2Array([p + Vector2(0, -20), p + Vector2(18, 12), p + Vector2(-18, 12), p + Vector2(0, -20)]), col2, 4.0)
				WaypointData.Kind.TARGET:
					draw_arc(p, 22.0, 0.0, TAU, 24, col2, 4.0)
					draw_arc(p, 11.0, 0.0, TAU, 16, col2, 4.0)
					draw_circle(p, 4.0, col2)
				WaypointData.Kind.RALLY:
					draw_polyline(PackedVector2Array([p + Vector2(0, -18), p + Vector2(18, 0), p + Vector2(0, 18), p + Vector2(-18, 0), p + Vector2(0, -18)]), col2, 4.0)
				_:
					draw_arc(p, 11.0, 0.0, TAU, 20, col2, 4.0)
					draw_circle(p, 3.0, col2)
			if (chart.hit == Hit.WAYPOINT and chart.hit_index == i) or chart.dragging == i:
				draw_arc(p, 30.0, 0.0, TAU, 28, HILITE, 5.0)
			var name: String = plan.label(i)
			if w.kind == WaypointData.Kind.BASE:
				name = "Baza"
			draw_string(_font, p + Vector2(24, -14), name, HORIZONTAL_ALIGNMENT_LEFT, -1, 24, col2)
			if w.altitude_ft > 0.0:
				draw_string(_font, p + Vector2(24, 12), "%s ft" % NavChart._ft(w.altitude_ft), HORIZONTAL_ALIGNMENT_LEFT, -1, 20, col2)

	## Pozycja zliczeniowa: ślad ołówkiem, namiary (trójkąty z godziną),
	## bieżąca pozycja i ramka prowadzenia na aktywny odcinek.
	func _draw_dr(plan: FlightPlan) -> void:
		var dr: DeadReckoning = chart.dr
		if dr == null:
			return
		var col: Color = Color(0.15, 0.3, 0.75)
		var pts: PackedVector2Array = PackedVector2Array()
		for p: Vector2 in dr.track:
			pts.append(chart.map_to_px(p))
		pts.append(chart.map_to_px(dr.position))
		for k: int in pts.size() - 1:
			if k % 2 == 0:
				draw_line(pts[k], pts[k + 1], col, 3.0, true)
		for f: Vector3 in dr.fixes:
			var fp: Vector2 = chart.map_to_px(Vector2(f.x, f.y))
			draw_polyline(PackedVector2Array([fp + Vector2(0, -14), fp + Vector2(12, 8), fp + Vector2(-12, 8), fp + Vector2(0, -14)]), col, 3.0)
			draw_string(_font, fp + Vector2(14, 22), plan.clock(f.z / 60.0), HORIZONTAL_ALIGNMENT_LEFT, -1, 18, col)
		var c: Vector2 = chart.map_to_px(dr.position)
		draw_arc(c, 14.0, 0.0, TAU, 24, col, 4.0)
		draw_line(c + Vector2(-22, 0), c + Vector2(22, 0), col, 3.0)
		draw_line(c + Vector2(0, -22), c + Vector2(0, 22), col, 3.0)
		draw_string(_font, c + Vector2(18, -18), "DR " + plan.clock(dr.elapsed_s / 60.0), HORIZONTAL_ALIGNMENT_LEFT, -1, 22, col)
		# Ramka prowadzenia (prawy górny róg, pod różą).
		var alt: float = plan.waypoints[plan.active_leg + 1].altitude_ft if plan.active_leg + 1 < plan.waypoints.size() else 0.0
		var g: Dictionary = plan.guidance(dr.position, maxf(alt, 1000.0), plan.mission.cruise_ias_mph)
		var box: Rect2 = GUIDE_BOX
		draw_rect(box, Color(PAPER, 0.92))
		draw_rect(box, col, false, 2.0)
		var x: float = box.position.x + 16
		var y: float = box.position.y + 36
		var xtk: float = g["xtk_mi"]
		var lines: Array = [
			"POZYCJA ZLICZENIOWA %s" % plan.clock(dr.elapsed_s / 60.0),
			"odcinek: %s → %s" % [_short(plan, g["from"]), _short(plan, g["to"])],
			"od trasy: %.0f mi %s" % [absf(xtk), "w prawo" if xtk > 0.5 else ("w lewo" if xtk < -0.5 else "(na trasie)")],
			"do punktu: %.0f mi, %s (GS %.0f mph)" % [g["dist_mi"], NavMath.hm(g["ete_min"]), g["gs"]],
			"kurs do punktu: %03.0f° (geogr. %03.0f°)" % [g["heading"], g["course"]],
			"ostatni namiar: %s" % plan.clock(dr.fix_time_s / 60.0),
		]
		for k: int in lines.size():
			draw_string(_font, Vector2(x, y + 32.0 * k), lines[k], HORIZONTAL_ALIGNMENT_LEFT, 560, 24 if k > 0 else 26, col if k == 0 else INK)
		if chart.ship == null:
			return
		var ord: Dictionary = chart.ship.nav_order
		if not ord.is_empty():
			draw_string(_font, Vector2(x, ORDER_BTN.position.y - 12), "pilot ma (%s): %03.0f°, %s ft" % [
				plan.clock(ord["time_min"]), ord["heading"], NavChart._ft(ord["alt_ft"])], HORIZONTAL_ALIGNMENT_LEFT, 560, 22, Color(0.55, 0.15, 0.1))
		_button(ORDER_BTN, "PODAJ KURS PILOTOWI", chart.hit == Hit.ORDER, false, col)
		_button(AUTO_BTN, "CIĄGLE: " + ("WŁ" if chart.ship.nav_auto else "WYŁ"), chart.hit == Hit.AUTO, chart.ship.nav_auto, col)


	func _button(r: Rect2, text: String, hover: bool, on: bool, col: Color) -> void:
		draw_rect(r, Color(col, 0.85) if on else (Color(col, 0.18) if hover else Color(PAPER, 1.0)))
		draw_rect(r, col, false, 3.0 if hover else 2.0)
		draw_string(_font, r.position + Vector2(0, r.size.y * 0.5 + 9), text, HORIZONTAL_ALIGNMENT_CENTER, r.size.x, 24, PAPER if on else col)

	## Po zrzucie: punkt zrzutu i trafienia; po powrocie nad bazę także
	## prawdziwy ślad lotu (odprawa po misji).
	func _draw_result() -> void:
		if chart.ship == null or chart.ship.mission_result == null:
			return
		var r: MissionResult = chart.ship.mission_result
		if not r.bombed:
			return
		if r.returned:
			var pts: PackedVector2Array = PackedVector2Array()
			for p: Vector2 in r.truth_track:
				pts.append(chart.map_to_px(p))
			if pts.size() > 1:
				draw_polyline(pts, Color(RED, 0.8), 3.0, true)
			draw_string(_font, pts[-1] + Vector2(16, 40), "prawdziwy ślad", HORIZONTAL_ALIGNMENT_LEFT, -1, 20, RED)
		var rp: Vector2 = chart.map_to_px(r.release_true)
		var ip: Vector2 = chart.map_to_px(r.impact)
		draw_line(rp, ip, RED, 2.0)
		draw_circle(rp, 6.0, RED)
		draw_line(ip + Vector2(-12, -12), ip + Vector2(12, 12), RED, 4.0)
		draw_line(ip + Vector2(-12, 12), ip + Vector2(12, -12), RED, 4.0)

	func _draw_legend(plan: FlightPlan) -> void:
		var m: MissionData = plan.mission
		# Tytuł i prognoza wiatru w lewym górnym rogu (morze/ląd własny).
		var nm: int = plan.measured_winds.size()
		var res: PackedStringArray = chart.ship.mission_result.lines() if chart.ship != null and chart.ship.mission_result != null else PackedStringArray()
		var extra: float = (40 + 26 * nm if nm > 0 else 0) + 70.0 + (30.0 * res.size() + 20.0 if res.size() > 0 else 0.0)
		var box: Rect2 = Rect2(20, 20, 640, 250 + extra)
		draw_rect(box, Color(PAPER, 0.92))
		draw_rect(box, INK, false, 2.0)
		draw_string(_font, Vector2(34, 56), m.title, HORIZONTAL_ALIGNMENT_LEFT, 490, 26, INK)
		draw_string(_font, Vector2(34, 92), "Prognoza wiatru (z kierunku / mph):", HORIZONTAL_ALIGNMENT_LEFT, -1, 22, INK)
		for k: int in m.wind_alt_ft.size():
			var y: float = 124.0 + 26.0 * k
			draw_string(_font, Vector2(46, y), "%s ft" % NavChart._ft(m.wind_alt_ft[k]), HORIZONTAL_ALIGNMENT_LEFT, -1, 22, INK)
			draw_string(_font, Vector2(220, y), "%03.0f° / %.0f" % [m.wind_from_deg[k], m.wind_mph[k]], HORIZONTAL_ALIGNMENT_LEFT, -1, 22, INK)
		if nm > 0:
			var y0: float = 124.0 + 26.0 * m.wind_alt_ft.size() + 14.0
			draw_string(_font, Vector2(34, y0), "Zmierzony dryfomierzem:", HORIZONTAL_ALIGNMENT_LEFT, -1, 22, BLUE)
			for k: int in nm:
				var mw: Vector3 = plan.measured_winds[k]
				draw_string(_font, Vector2(46, y0 + 26.0 * (k + 1)), "%s ft" % NavChart._ft(mw.x), HORIZONTAL_ALIGNMENT_LEFT, -1, 22, BLUE)
				draw_string(_font, Vector2(220, y0 + 26.0 * (k + 1)), "%03.0f° / %.0f" % [mw.y, mw.z], HORIZONTAL_ALIGNMENT_LEFT, -1, 22, BLUE)
		# Czas nad celem z odprawy i z planu (krążenie nad zbiórką go ustawia).
		var yt: float = box.end.y - 50.0 - (30.0 * res.size() + 20.0 if res.size() > 0 else 0.0)
		var d: float = plan.tot_delta_min()
		var tcol: Color = INK if is_nan(d) or absf(d) <= m.target_window_min else RED
		draw_string(_font, Vector2(34, yt), plan.tot_text(), HORIZONTAL_ALIGNMENT_LEFT, 610, 22, tcol)
		if res.size() > 0:
			var r: MissionResult = chart.ship.mission_result
			var rcol: Color = Color(0.1, 0.45, 0.15) if r.miss_mi <= MissionResult.HIT_MI else (HILITE.darkened(0.3) if r.miss_mi <= MissionResult.NEAR_MI else RED)
			for k: int in res.size():
				draw_string(_font, Vector2(34, yt + 40.0 + 30.0 * k), res[k], HORIZONTAL_ALIGNMENT_LEFT, 610, 24 if k == 0 else 21, rcol if k == 0 else INK)
		# Róża: strzałka północy i podziałka 100 mil.
		var rc: Vector2 = Vector2(TEX.x - 110, 120)
		draw_arc(rc, 60.0, 0.0, TAU, 40, INK, 2.0)
		draw_colored_polygon(PackedVector2Array([rc + Vector2(0, -58), rc + Vector2(12, 0), rc + Vector2(-12, 0)]), INK)
		draw_line(rc + Vector2(0, 0), rc + Vector2(0, 58), INK, 2.0)
		draw_string(_font, rc + Vector2(-9, -66), "N", HORIZONTAL_ALIGNMENT_LEFT, -1, 28, INK)
		var px_per_mi: float = float(TEX.x) / (m.map_max.x - m.map_min.x)
		var sb: Vector2 = Vector2(TEX.x - 80 - 100.0 * px_per_mi, MAP_H - 50)
		for k: int in 4:
			var x0: float = sb.x + 25.0 * px_per_mi * k
			draw_rect(Rect2(x0, sb.y, 25.0 * px_per_mi, 10), INK if k % 2 == 0 else PAPER)
		draw_rect(Rect2(sb, Vector2(100.0 * px_per_mi, 10)), INK, false, 2.0)
		draw_string(_font, sb + Vector2(0, -8), "0      25      50      75     100 mil", HORIZONTAL_ALIGNMENT_LEFT, -1, 18, INK)

	## Wysokość wiersza dziennika: mieści wszystkie odcinki i podsumowanie.
	func row_h() -> float:
		var n: int = maxi(chart.plan.legs.size(), 1)
		return clampf((TEX.y - LOG_TOP - 53.0 - 110.0) / n, 22.0, ROW_H_MAX)

	## Wiersz dziennika pod punktem arkusza (-1 = żaden).
	func log_row_at(px: Vector2) -> int:
		var y0: float = LOG_TOP + 53.0
		if px.y < y0:
			return -1
		return int((px.y - y0) / row_h())

	func _draw_log(plan: FlightPlan) -> void:
		var top: float = LOG_TOP
		draw_string(_font, Vector2(30, MAP_H + 48), "DZIENNIK NAWIGATORA — start %s, paliwo na pokładzie %.0f gal (rozruch i kołowanie %.0f gal); * wiatr zmierzony" % [
			plan.clock(0.0), plan.fuel_on_board_gal, plan.mission.chart().start_taxi_gal], HORIZONTAL_ALIGNMENT_LEFT, -1, 28, INK)
		for c: Array in COLS:
			draw_string(_font, Vector2(c[1], top + 34), c[0], HORIZONTAL_ALIGNMENT_LEFT, -1, 22, INK)
		var rh: float = row_h()
		var fs: int = int(clampf(rh * 0.55, 16.0, 24.0))
		draw_line(Vector2(20, top + 51.0), Vector2(TEX.x - 20, top + 51.0), INK, 2.0)
		var hl: int = chart.hit_index if chart.hit == Hit.LEG or chart.hit == Hit.LOG_ROW else -1
		if chart.hit == Hit.WAYPOINT and chart.hit_index > 0:
			hl = chart.hit_index - 1
		for k: int in plan.legs.size():
			var l: FlightPlan.Leg = plan.legs[k]
			var y: float = top + 53.0 + rh * k
			if k == hl:
				draw_rect(Rect2(20, y, TEX.x - 40, rh), Color(HILITE, 0.25))
			var ty: float = y + rh * 0.72
			var col: Color = RED if l.fuel_left_gal < plan.mission.reserve_gal else INK
			var name: String = "%s → %s" % [_short(plan, l.from), _short(plan, l.to)]
			var cells: Array = [name, "%03.0f°" % l.course, ("%03.0f/%.0f" % [l.wind_from, l.wind_mph]) + ("*" if plan.is_measured(l.alt_ft) else ""), "%+.0f°" % l.wca,
					"%03.0f°" % l.heading, NavChart._ft(l.alt_ft), "%.0f" % l.tas_mph, "%.0f" % l.gs_mph, "%.0f" % l.distance_mi,
					NavMath.hm(l.minutes), plan.clock(l.eta_min), "%.0f" % l.fuel_gal, "%.0f" % l.fuel_left_gal,
					"%.0f" % l.flak_mi if l.flak_mi > 0.5 else "—"]
			for c: int in cells.size():
				draw_string(_font, Vector2(COLS[c][1], ty), cells[c], HORIZONTAL_ALIGNMENT_LEFT, -1, fs, col)
			draw_line(Vector2(20, y + rh), Vector2(TEX.x - 20, y + rh), Color(INK, 0.2), 1.0)
		var yt: float = top + 53.0 + rh * plan.legs.size() + 40
		draw_string(_font, Vector2(30, yt), "RAZEM: %s lotu, lądowanie %s, zużycie %.0f gal, zostaje %.0f gal (rezerwa %.0f), w strefach flaku %.0f mi" % [
			NavMath.hm(plan.total_min), plan.clock(plan.total_min), plan.total_fuel_gal, plan.landing_fuel_gal,
			plan.mission.reserve_gal, plan.flak_mi], HORIZONTAL_ALIGNMENT_LEFT, -1, 26, INK)
		var vcol: Color = Color(0.1, 0.45, 0.15) if plan.verdict == FlightPlan.Verdict.OK else (HILITE.darkened(0.3) if plan.verdict == FlightPlan.Verdict.TIGHT else RED)
		draw_string(_font, Vector2(30, yt + 44), plan.verdict_text(), HORIZONTAL_ALIGNMENT_LEFT, -1, 32, vcol)

	func _short(plan: FlightPlan, i: int) -> String:
		var s: String = plan.label(i)
		if plan.waypoints[i].kind == WaypointData.Kind.BASE or plan.waypoints[i].kind == WaypointData.Kind.HOME:
			return "Baza"
		return s.left(18)
