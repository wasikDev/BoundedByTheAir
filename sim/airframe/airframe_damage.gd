## Płatowiec z uszkodzeniami (docs/AIRFRAME.md §3–5): poszycie, konstrukcja,
## sterowanie linkami i klapy, z jednym rejestrem celów trafień obejmującym
## też awionikę i elementy instalacji pokładowych (SystemFault).
##
## Krok w FlightModel: `pre_step` (klapy, wpływ dziur na panele,
## rozdzieranie poszycia) -> panele liczą siły z `actual_deflection` ->
## `post_step` (momenty gnące w przekrojach, pęknięcia, odpadanie części).
## Trafienie: `apply_hit(HitEvent)` — tor przez cele uporządkowane wzdłuż
## promienia, energia pochłaniana po drodze, HE: podmuch + odłamki.
## Zdarzenia (dla grafiki i efektów) w `events` i sygnale `damage_event`.
class_name AirframeDamage
extends RefCounted

signal damage_event(event: Dictionary)

const G: float = 9.80665
## Energia pochłaniana przez materiał poszycia na mm grubości [J].
const SKIN_J_PER_MM: Dictionary = {
	SkinPanelData.Mat.DURAL: 120.0, SkinPanelData.Mat.FABRIC: 4.0,
	SkinPanelData.Mat.GLASS: 40.0, SkinPanelData.Mat.PLEXI: 15.0,
	SkinPanelData.Mat.ARMOR: 1100.0,
}
const FRAGMENTS_HE: int = 24
## Promień trafienia linki sterów [m] (linka ~5 mm z prowadnicami). Było
## 0,03 m: seria od ogona wzdłuż kadłuba (14 trafień) przecinała obie gałęzie
## linek lotek i samolotu nie dało się utrzymać.
const CABLE_HIT_R: float = 0.012
## Podmuch HE uszkadza linkę tylko z bliska [m].
const BLAST_CABLE_M: float = 0.15

var d: AirframeData
var fm: FlightModel
var skin: Array[SkinPanel] = []
var members: Array[StructureMember] = []
var channels: Array[ControlChannel] = []
var flaps: FlapSystem
var avionics: Avionics
var targets: Array[DamageTarget] = []
## Zdarzenia od ostatniego `take_events()`.
var events: Array[Dictionary] = []
## Przeciąg w strefach kadłuba [m/s] (dziury), ciśnienie kabiny [Pa wzgl. statyki].
var cabin_draft: Dictionary = {}
var cabin_dp_pa: float = 0.0
## Panel FDM (indeks) -> [kanał, indeks powierzchni w kanale].
var _surface_channel: Dictionary = {}
var _panel_index: Dictionary = {}
## Panel FDM (indeks) -> strona klap 0/1.
var _flap_side: Dictionary = {}
var _skin_by_panel: Dictionary = {}
var _sections: Dictionary = {}
var _rng: RandomNumberGenerator = RandomNumberGenerator.new()
var _holed: Array[SkinPanel] = []
var _aero_dirty: bool = false
var _step_i: int = 0
## Obciążenia konstrukcji liczone co N kroków (30 Hz przy 120 Hz).
const LOAD_EVERY: int = 4


func _init(p_data: AirframeData, p_fm: FlightModel) -> void:
	d = p_data
	fm = p_fm
	_rng.seed = p_data.seed
	for i: int in fm.panels.size():
		_panel_index[fm.panels[i].data.name] = i
	for sd: SkinPanelData in p_data.skin:
		var sp: SkinPanel = SkinPanel.new(sd)
		skin.append(sp)
		if sd.aero_panel != &"" and _panel_index.has(sd.aero_panel):
			var pi: int = _panel_index[sd.aero_panel]
			if not _skin_by_panel.has(pi):
				_skin_by_panel[pi] = []
			(_skin_by_panel[pi] as Array).append(sp)
	for md: StructureMemberData in p_data.members:
		var m: StructureMember = StructureMember.new(md)
		members.append(m)
		if not _sections.has(md.section):
			_sections[md.section] = []
		(_sections[md.section] as Array).append(m)
	var by_id: Dictionary = {}
	for k: int in p_data.channels.size():
		var cd: ControlChannelData = p_data.channels[k]
		var ch: ControlChannel = ControlChannel.new(cd, p_data.seed * 31 + k)
		channels.append(ch)
		by_id[cd.id] = ch
		for n: String in cd.surfaces:
			if _panel_index.has(StringName(n)):
				var pi: int = _panel_index[StringName(n)]
				_surface_channel[pi] = [ch, ch.panel_indices.size()]
				ch.add_panel(pi, _channel_sign(fm.panels[pi].data))
	for ch: ControlChannel in channels:
		if ch.d.tab != &"":
			ch.tab = by_id.get(ch.d.tab) as ControlChannel
	if p_data.flaps != null:
		flaps = FlapSystem.new(p_data.flaps)
		for n: String in p_data.flaps.panels_left:
			if _panel_index.has(StringName(n)):
				_flap_side[_panel_index[StringName(n)]] = 0
		for n: String in p_data.flaps.panels_right:
			if _panel_index.has(StringName(n)):
				_flap_side[_panel_index[StringName(n)]] = 1
		flaps.position[0] = fm.flap_position
		flaps.position[1] = fm.flap_position
	_build_targets()


## Awionika jako cel trafień (tarcze, Pitot, przewody).
func attach_avionics(p_avionics: Avionics) -> void:
	avionics = p_avionics
	if avionics != null:
		targets.append_array(avionics.damage_targets())


func channel(channel_id: StringName) -> ControlChannel:
	for ch: ControlChannel in channels:
		if ch.d.id == channel_id:
			return ch
	return null


func skin_panel(panel_id: StringName) -> SkinPanel:
	for sp: SkinPanel in skin:
		if sp.id == panel_id:
			return sp
	return null


func member(member_id: StringName) -> StructureMember:
	for m: StructureMember in members:
		if m.id == member_id:
			return m
	return null


func take_events() -> Array[Dictionary]:
	var out: Array[Dictionary] = events
	events = []
	return out


# --- krok ---------------------------------------------------------------------

## Przed panelami: klapy L/P, klapki trymu, skutki dziur na panelach.
func pre_step(dt: float, flap_step_frac: float) -> void:
	_dt = dt
	var q_ref: float = 0.5 * fm.atmosphere.density(fm.state.altitude()) * fm.airspeed_true * fm.airspeed_true
	if flaps != null:
		flaps.step(dt, fm.controls.flaps, flap_step_frac, q_ref)
		# Wskaźnik klap B-17F: nadajnik po jednej stronie (HIST-TODO: lewa).
		fm.flap_position = flaps.position[0]
		if fm._flap_motor != null:
			fm._flap_motor.load_factor = 4.0 if flaps.motor_stalled else 1.0
	for ch: ControlChannel in channels:
		if ch.d.kind == ControlChannelData.Kind.TAB:
			ch.step_tab(dt, _trim_for(ch) * ch.d.tab_max_deg)
	for ch: ControlChannel in channels:
		if ch.tab != null:
			ch.tab_deg = ch.tab.tab_deg
	# Poszycie: tylko panele z dziurami (lista odświeżana po trafieniach
	# i co kilka kroków); wpływ na panele FDM liczony, gdy coś się zmieniło.
	_step_i += 1
	if _step_i % 16 == 0:
		_refresh_holed()
	var changed: bool = _aero_dirty
	for sp: SkinPanel in _holed:
		var a0: float = sp.open_area_m2
		if sp.step(dt, q_ref):
			_event({"type": "panel_detached", "id": sp.id, "pos": sp.d.center, "normal": sp.d.normal, "size": sp.d.size})
		changed = changed or sp.open_area_m2 != a0
	if changed:
		_apply_aero()
		_update_cabin(q_ref)
		_aero_dirty = false
	elif _step_i % 30 == 0 and not _holed.is_empty():
		_update_cabin(q_ref)


func _refresh_holed() -> void:
	var before: int = _holed.size()
	_holed.clear()
	for sp: SkinPanel in skin:
		if not sp.holes.is_empty() or sp.detached:
			_holed.append(sp)
	if _holed.size() != before:
		_aero_dirty = true


func _apply_aero() -> void:
	for pi: Variant in _skin_by_panel:
		var p: AeroPanel = fm.panels[int(pi)]
		var s_area: float = maxf(p.area, 1e-3)
		var cd_extra: float = 0.0
		var cl_loss: float = 0.0
		var le_torn: bool = false
		for sp: SkinPanel in _skin_by_panel[pi]:
			var frac: float = sp.open_area_m2 / s_area if not sp.detached else sp.d.area_m2() / s_area
			cd_extra += d.hole_cd_k * frac
			cl_loss += frac * (d.hole_cl_k_upper if sp.d.upper else d.hole_cl_k_lower)
			le_torn = le_torn or (sp.detached and sp.d.leading_edge)
		p.cd_extra = cd_extra + (0.05 if le_torn else 0.0)
		p.cl_factor = clampf(1.0 - cl_loss - (0.15 if le_torn else 0.0), 0.2, 1.0)


## Wychylenie panelu po linkach/klapach; `cmd_deg` = polecenie z kabiny.
func actual_deflection(panel_i: int, cmd_deg: float) -> float:
	var p: AeroPanel = fm.panels[panel_i]
	if _flap_side.has(panel_i):
		return flaps.position[int(_flap_side[panel_i])] * p.data.control_max_deg
	if not _surface_channel.has(panel_i):
		return cmd_deg
	var e: Array = _surface_channel[panel_i]
	var ch: ControlChannel = e[0]
	var k: int = e[1]
	if ch.is_intact():
		ch.deflection[k] = cmd_deg
		return cmd_deg
	var alpha_flow: float = p.alpha_deg - p.data.control_effectiveness * ch.deflection[k]
	return ch.step_surface(k, _dt, cmd_deg, alpha_flow, p.dynamic_pressure, p.data.control_max_deg)


var _dt: float = 1.0 / 120.0


## Po panelach: obciążenia przekrojów, zmęczenie, pęknięcia, odpadanie.
func post_step(dt: float) -> void:
	if _step_i % LOAD_EVERY != 0:
		return
	dt *= LOAD_EVERY
	for sec: Variant in _sections:
		var list: Array = _sections[sec]
		var m0: StructureMember = list[0]
		var moment: float = _section_moment(m0.d)
		var cap_share: float = 0.0
		var any_alive: bool = false
		for m: StructureMember in list:
			cap_share += m.capacity_share()
			any_alive = any_alive or not m.failed
		if not any_alive:
			continue
		var capacity: float = m0.d.allowable_nm * maxf(cap_share, 1e-3)
		var ratio: float = absf(moment) / capacity
		for m: StructureMember in list:
			m.fatigue(dt, ratio)
		if ratio > 1.0:
			# Najsłabszy sprawny element pęka; reszta przejmuje obciążenie.
			var weakest: StructureMember = null
			for m: StructureMember in list:
				if not m.failed and (weakest == null or m.capacity_share() < weakest.capacity_share()):
					weakest = m
			weakest.failed = true
			weakest.health = 0.0
			_event({"type": "member_failed", "id": weakest.id, "pos": weakest.position, "load_ratio": ratio})
		_check_section(StringName(str(sec)))
	# Drgania od swobodnych sterów i oderwanych części -> przyrządy.
	var vib: float = 0.0
	for ch: ControlChannel in channels:
		if ch.floating:
			vib += 0.15
	for sp: SkinPanel in _holed:
		if sp.detached:
			vib += 0.05
	if avionics != null:
		avionics.extra_vibration = clampf(vib, 0.0, 1.0)
		avionics.cabin_dp_pa = cabin_dp_pa


## Moment gnący w przekroju od paneli na zewnątrz (siła nośna z ostatniego
## kroku: cl · q · S wzdłuż normalnej), wokół osi zginania.
func _section_moment(md: StructureMemberData) -> float:
	var m: float = 0.0
	var axis: Vector3 = md.bending_axis.normalized()
	for n: String in md.outboard_panels:
		if not _panel_index.has(StringName(n)):
			continue
		var p: AeroPanel = fm.panels[_panel_index[StringName(n)]]
		if p.detached:
			continue
		var f: Vector3 = p.normal * (p.cl * p.dynamic_pressure * p.area)
		m += (p.data.position - md.station).cross(f).dot(axis)
	return m


func _check_section(sec: StringName) -> void:
	var list: Array = _sections[sec]
	for m: StructureMember in list:
		if not m.failed:
			return
	var m0: StructureMember = list[0]
	var lost: PackedStringArray = PackedStringArray()
	for n: String in m0.d.outboard_panels:
		if _panel_index.has(StringName(n)):
			var p: AeroPanel = fm.panels[_panel_index[StringName(n)]]
			if not p.detached:
				p.detached = true
				lost.append(n)
	if not lost.is_empty():
		_event({"type": "section_lost", "id": sec, "pos": m0.d.station, "panels": lost})
		# Linki biegnące przez oderwaną część są zerwane.
		for ch: ControlChannel in channels:
			for c: ControlCable in ch.cables():
				for pt: Vector3 in c.route:
					if _outboard_of(pt, m0.d):
						c.cut = true


static func _outboard_of(pt: Vector3, md: StructureMemberData) -> bool:
	# Na zewnątrz przekroju = dalej od osi kadłuba w kierunku rozpiętości
	# (skrzydła) albo dalej do tyłu (ogon).
	if md.kind == StructureMemberData.Kind.LONGERON:
		return pt.z > md.station.z
	if absf(md.station.x) > 0.5:
		return signf(pt.x) == signf(md.station.x) and absf(pt.x) > absf(md.station.x)
	return pt.y > md.station.y + 0.3


## Ciśnienie i przeciąg w kabinie od otwartych dziur w kadłubie.
func _update_cabin(q_ref: float) -> void:
	var open_total: float = 0.0
	cabin_draft.clear()
	for sp: SkinPanel in skin:
		if sp.d.aero_panel != &"" or sp.d.zone == &"":
			continue
		var a: float = sp.open_area_m2
		if a <= 0.0:
			continue
		open_total += a
		var v: float = sqrt(2.0 * q_ref / 1.2) * clampf(sqrt(a) * 2.0, 0.0, 0.6)
		cabin_draft[sp.d.zone] = float(cabin_draft.get(sp.d.zone, 0.0)) + v
	# Szczelny kadłub ~cp; dziury zbliżają kabinę do ciśnienia przy dziurach (~0).
	cabin_dp_pa = d.cabin_cp * q_ref * (1.0 - clampf(open_total / 0.5, 0.0, 0.8))


func _trim_for(ch: ControlChannel) -> float:
	if ch.trim_source < 0:
		var id_s: String = String(ch.d.id)
		ch.trim_source = 1 if id_s.contains("elevator") else 2 if id_s.contains("rudder") else 3 if id_s.contains("aileron") else 0
	match ch.trim_source:
		1:
			return fm.controls.elevator_trim
		2:
			return fm.controls.rudder_trim
		3:
			return fm.controls.aileron_trim
	return 0.0


## Znak „gałąź +” (dodatnie wejście kanału) w wychyleniu panelu — tak jak
## FlightModel._deflection_for.
static func _channel_sign(s: SurfaceData) -> float:
	match s.control:
		SurfaceData.ControlSurface.AILERON_LEFT:
			return 1.0
		SurfaceData.ControlSurface.AILERON_RIGHT:
			return -1.0
		SurfaceData.ControlSurface.ELEVATOR:
			return -1.0
		SurfaceData.ControlSurface.RUDDER:
			return -signf(s.normal.x)
	return 1.0


func _event(e: Dictionary) -> void:
	events.append(e)
	damage_event.emit(e)


# --- trafienia ----------------------------------------------------------------

func _build_targets() -> void:
	for sp: SkinPanel in skin:
		var b: Basis = sp.d.basis()
		var t: DamageTarget = DamageTarget.box(StringName("skin/%s" % sp.id), sp.d.center, b,
				Vector3(0.5 * sp.d.size.x, 0.5 * sp.d.size.y, 0.01), DamageTarget.Kind.SKIN, 0.0, self, sp)
		if sp.d.material == SkinPanelData.Mat.ARMOR:
			t.kind = DamageTarget.Kind.ARMOR
		targets.append(t)
	for m: StructureMember in members:
		targets.append(DamageTarget.polyline(StringName("structure/%s" % m.id), PackedVector3Array([m.d.from, m.d.to]),
				m.d.radius_m, DamageTarget.Kind.STRUCTURE, 0.0, self, m))
	for ch: ControlChannel in channels:
		for c: ControlCable in ch.cables():
			if c.route.size() >= 2:
				targets.append(DamageTarget.polyline(StringName("cable/%s" % c.id), c.route, CABLE_HIT_R, DamageTarget.Kind.CABLE, 50.0, self, [ch, c]))
		for hp: Vector3 in ch.d.hinge_points:
			targets.append(DamageTarget.sphere(StringName("hinge/%s" % ch.d.id), hp, 0.08, DamageTarget.Kind.STRUCTURE, 500.0, self, [ch, null]))
	if flaps != null:
		var fd: FlapSystemData = flaps.d
		for s: int in 2:
			var tube: PackedVector3Array = fd.tube_left if s == 0 else fd.tube_right
			if tube.size() >= 2:
				targets.append(DamageTarget.polyline(StringName("flaps/tube_%d" % s), tube, 0.04, DamageTarget.Kind.STRUCTURE, 300.0, self, ["tube", s]))
			targets.append(DamageTarget.sphere(StringName("flaps/jack_%d" % s), fd.jack_left if s == 0 else fd.jack_right, 0.08, DamageTarget.Kind.STRUCTURE, 400.0, self, ["jack", s]))
	if fm.systems != null:
		_add_system_targets(fm.systems)


## Elementy instalacji: kula w położeniu elementu; połączenia DC i przewody
## płynów także jako odcinek między węzłami.
func _add_system_targets(sys: AircraftSystems) -> void:
	var r: float = d.system_hit_radius_m
	for net: DcNetwork in sys.dc:
		for b: DcBus in net.buses:
			targets.append(DamageTarget.sphere(StringName("%s/%s" % [net.id, b.id]), b.position, r * 1.5, DamageTarget.Kind.SYSTEM, 150.0, self, b))
		for s: DcSource in net.sources:
			targets.append(DamageTarget.sphere(StringName("%s/%s" % [net.id, s.id]), s.position, r * 1.5, DamageTarget.Kind.SYSTEM, 600.0, self, s))
		for ld: DcLoad in net.loads:
			targets.append(DamageTarget.sphere(StringName("%s/%s" % [net.id, ld.id]), ld.position, r, DamageTarget.Kind.SYSTEM, 300.0, self, ld))
		for lk: DcLink in net.links:
			var pts: PackedVector3Array = PackedVector3Array()
			if lk.from_i >= 0 and lk.to_i >= 0:
				pts = PackedVector3Array([net.buses[lk.from_i].position, lk.position, net.buses[lk.to_i].position])
			if pts.size() >= 2:
				targets.append(DamageTarget.polyline(StringName("%s/%s" % [net.id, lk.id]), pts, 0.03, DamageTarget.Kind.SYSTEM, 30.0, self, lk))
	for net: FluidNetwork in sys.fluids:
		for n: FluidNode in net.nodes:
			var rr: float = r
			if n.d.kind == FluidNodeData.Kind.TANK:
				rr = clampf(pow(n.d.volume_l / 1000.0, 1.0 / 3.0) * 0.55, 0.15, 1.2)
			targets.append(DamageTarget.sphere(StringName("%s/%s" % [net.id, n.id]), n.position, rr, DamageTarget.Kind.SYSTEM, 200.0, self, [net, n]))
		for l: FluidLink in net.links:
			targets.append(DamageTarget.sphere(StringName("%s/%s" % [net.id, l.id]), l.position, r * 0.6, DamageTarget.Kind.SYSTEM, 150.0, self, [net, l]))


## Trafienie: zwraca listę id trafionych celów (w kolejności toru).
func apply_hit(hit: HitEvent) -> PackedStringArray:
	var rng: RandomNumberGenerator = RandomNumberGenerator.new()
	rng.seed = hit.seed
	var touched: PackedStringArray = PackedStringArray()
	_trace(hit, hit.origin, hit.direction, hit.energy_j, hit.caliber_m, hit.kind, rng, touched, 0)
	_refresh_holed()
	_aero_dirty = true
	return touched


func _trace(hit: HitEvent, o: Vector3, dir: Vector3, energy: float, caliber: float, kind: HitEvent.Kind, rng: RandomNumberGenerator, touched: PackedStringArray, depth: int) -> void:
	var hits: Array = []
	for t: DamageTarget in targets:
		var iv: Vector2 = t.intersect(o, dir, hit.max_range_m, caliber * 0.5)
		if iv.x >= 0.0:
			hits.append([iv.x, iv.y, t])
	hits.sort_custom(func(a: Array, b: Array) -> bool: return float(a[0]) < float(b[0]))
	var e: float = energy
	var tumbled: bool = false
	for h: Array in hits:
		if e <= 1.0:
			return
		var t: DamageTarget = h[2]
		var p: Vector3 = o + dir * float(h[0])
		var path_m: float = maxf(float(h[1]) - float(h[0]), 0.0)
		touched.append(String(t.id))
		var absorbed: float
		if kind == HitEvent.Kind.HE and t.kind != DamageTarget.Kind.CABLE:
			# Zapalnik uderzeniowy: wybuch na pierwszej przeszkodzie.
			_detonate(hit, p, dir, t, rng, touched, depth)
			return
		absorbed = _damage(t, p, dir, e, caliber, kind, path_m, tumbled, rng)
		if t.kind == DamageTarget.Kind.STRUCTURE or t.kind == DamageTarget.Kind.ARMOR:
			tumbled = true
		e -= absorbed


## Podmuch i odłamki HE w punkcie p.
func _detonate(hit: HitEvent, p: Vector3, dir: Vector3, first: DamageTarget, rng: RandomNumberGenerator, touched: PackedStringArray, depth: int) -> void:
	var scale: float = pow(maxf(hit.he_kg, 1e-4) / 0.0186, 1.0 / 3.0)
	var r_blast: float = 0.55 * scale
	_event({"type": "explosion", "pos": p, "radius": r_blast, "he_kg": hit.he_kg})
	# Duża rozerwana dziura w pierwszym panelu poszycia.
	if first.payload is SkinPanel:
		var sp: SkinPanel = first.payload as SkinPanel
		var h: Dictionary = sp.add_hole(p, rng.randf_range(0.25, 0.45) * scale, false, HitEvent.Kind.HE, rng)
		h["dir"] = dir
		_hole_event(h)
	# Podmuch: wszystko w promieniu dostaje energię ∝ 1/r².
	# Linkę stalową przecina odłamek (tory poniżej), nie fala podmuchu
	# z pół metra: podmuch sięga tylko najbliższej linki w BLAST_CABLE_M
	# (linki steru wysokości i kierunku biegną obok siebie w podłodze, jeden
	# pocisk 20 mm przecinał naraz cztery i samolot spadał po krótkiej serii).
	var cable_t: DamageTarget = null
	var cable_d: float = BLAST_CABLE_M
	for t: DamageTarget in targets:
		if t == first:
			continue
		if t.center.distance_to(p) - t.bounding_radius() > r_blast:
			continue
		var dist: float = t.distance_to(p)
		if t.kind == DamageTarget.Kind.CABLE:
			if dist < cable_d:
				cable_d = dist
				cable_t = t
			continue
		if dist < r_blast:
			var e_blast: float = 4000.0 * scale * scale * scale / (1.0 + 25.0 * dist * dist)
			touched.append(String(t.id))
			_damage(t, p, (t.center - p).normalized(), e_blast, 0.02, HitEvent.Kind.HE, 0.0, true, rng)
	if cable_t != null:
		touched.append(String(cable_t.id))
		_damage(cable_t, p, (cable_t.center - p).normalized(), 4000.0 * scale * scale * scale / (1.0 + 25.0 * cable_d * cable_d),
				0.02, HitEvent.Kind.HE, 0.0, true, rng)
	# Odłamki: stożek do przodu (pocisk leciał dalej), energia ~300 J.
	if depth > 0:
		return
	for k: int in FRAGMENTS_HE:
		var spread: Vector3 = Vector3(rng.randfn(0.0, 0.6), rng.randfn(0.0, 0.6), rng.randfn(0.0, 0.6))
		var fdir: Vector3 = (dir + spread).normalized()
		_trace(hit, p + fdir * 0.02, fdir, rng.randf_range(80.0, 500.0), rng.randf_range(0.004, 0.012), HitEvent.Kind.FRAGMENT, rng, touched, depth + 1)


## Skutek dla jednego celu; zwraca pochłoniętą energię [J].
func _damage(t: DamageTarget, p: Vector3, dir: Vector3, e: float, caliber: float, kind: HitEvent.Kind, path_m: float, tumbled: bool, rng: RandomNumberGenerator) -> float:
	if t.handler != self and t.handler != null:
		return t.handler.on_damage(t, p, e, null, rng)
	var pl: Variant = t.payload
	if pl is SkinPanel:
		var sp: SkinPanel = pl as SkinPanel
		var cap: float = float(SKIN_J_PER_MM[sp.d.material]) * sp.d.thickness_mm
		var absorbed: float = minf(e, cap)
		var exit: bool = dir.dot(sp.d.normal.normalized()) > 0.0
		var diam: float = caliber * (1.1 if not exit else (2.2 if tumbled else 1.5))
		if kind == HitEvent.Kind.FRAGMENT:
			diam = caliber * rng.randf_range(1.0, 2.0)
		if kind == HitEvent.Kind.HE:
			diam = rng.randf_range(0.05, 0.15)
		if absorbed < e or sp.d.material == SkinPanelData.Mat.ARMOR and e > cap * 0.3:
			var h: Dictionary = sp.add_hole(p, maxf(diam, 0.005), exit, kind, rng)
			h["dir"] = dir
			if absorbed >= e:
				h["dent"] = true  # pancerz zatrzymał: wgniecenie/odprysk
			_hole_event(h)
		return absorbed
	if pl is StructureMember:
		var m: StructureMember = pl as StructureMember
		var absorbed2: float = minf(e, 1500.0 + e * 0.4)
		var was_failed: bool = m.failed
		m.take_energy(absorbed2 * (3.0 if kind == HitEvent.Kind.HE else 1.0))
		_event({"type": "structure_hit", "id": m.id, "pos": p, "health": m.health})
		if m.failed and not was_failed:
			_event({"type": "member_failed", "id": m.id, "pos": p, "load_ratio": 0.0})
			_check_section(m.d.section)
		return absorbed2
	if pl is Array and (pl as Array).size() == 2 and (pl as Array)[0] is ControlChannel:
		var ch: ControlChannel = (pl as Array)[0]
		var c: ControlCable = (pl as Array)[1]
		if c == null:
			# Zawias / popychacz: pocisk z kilku kJ czasem klinuje ster,
			# odłamek rzadko (kula trafienia 8 cm obejmuje też okucia obok).
			if rng.randf() < (0.3 if e > 2000.0 else 0.08):
				ch.jam(rng)
				_event({"type": "control_jammed", "id": ch.d.id, "pos": p})
			return minf(e, 500.0)
		var was_cut: bool = c.cut
		c.take_hit(e, rng)
		if c.cut and not was_cut:
			_event({"type": "cable_cut", "id": c.id, "pos": p})
		return minf(e, 50.0)
	if pl is Array and (pl as Array).size() == 2 and (pl as Array)[0] is String:
		var what: String = (pl as Array)[0]
		var side: int = (pl as Array)[1]
		if what == "tube":
			flaps.damage_tube(side, e, rng)
		else:
			flaps.damage_jack(side, rng)
		_event({"type": "flap_damaged", "side": side, "part": what, "pos": p})
		return minf(e, 400.0)
	return _damage_system(t, p, e, caliber, kind, rng)


## Element instalacji (docs/SYSTEMS.md §11.1) -> SystemFault.
func _damage_system(t: DamageTarget, p: Vector3, e: float, caliber: float, kind: HitEvent.Kind, rng: RandomNumberGenerator) -> float:
	var pl: Variant = t.payload
	var area_mm2: float = PI * 0.25 * pow(caliber * 1000.0 * (1.5 if kind == HitEvent.Kind.HE else 1.1), 2.0)
	var fault: SystemFault = null
	var el: SystemElement = null
	if pl is Array and (pl as Array).size() == 2 and (pl as Array)[0] is FluidNetwork:
		var net: FluidNetwork = (pl as Array)[0]
		el = (pl as Array)[1]
		if el is FluidNode:
			var prev: float = el.fault_value(SystemFault.Kind.LEAK, 0.0)
			var n: FluidNode = el as FluidNode
			var where: float = clampf(0.5 + (p.y - n.position.y) / maxf(t.radius * 2.0, 0.1), 0.0, 1.0)
			fault = SystemFault.make(SystemFault.Kind.LEAK, prev + area_mm2, where)
		elif el is FluidLink:
			var l: FluidLink = el as FluidLink
			if l.d.kind == FluidLinkData.Kind.PUMP:
				fault = SystemFault.make(SystemFault.Kind.SEIZED) if rng.randf() < 0.5 else SystemFault.make(SystemFault.Kind.DEGRADED, rng.randf_range(0.2, 0.6))
			elif l.d.kind == FluidLinkData.Kind.VALVE and rng.randf() < 0.5:
				fault = SystemFault.make(SystemFault.Kind.STUCK, l.open)
			else:
				# Przewód przy zaworze/pompie: wyciek z sąsiedniego węzła.
				var ni: int = l.from_i if l.from_i >= 0 else l.to_i
				if ni >= 0:
					var nn: FluidNode = net.nodes[ni]
					nn.add_fault(SystemFault.make(SystemFault.Kind.LEAK, nn.fault_value(SystemFault.Kind.LEAK, 0.0) + area_mm2, 0.5))
					_event({"type": "system_fault", "id": StringName("%s/%s" % [net.id, nn.id]), "fault": "LEAK", "pos": p, "fluid": net.fluid_name()})
				fault = SystemFault.make(SystemFault.Kind.BLOCK, rng.randf_range(0.3, 0.9))
		if fault != null:
			el.add_fault(fault)
			_event({"type": "system_fault", "id": t.id, "fault": SystemFault.Kind.keys()[fault.kind], "pos": p, "fluid": net.fluid_name()})
		_incendiary(kind, el)
		return minf(e, t.hardness_j_per_m * 0.3)
	el = pl as SystemElement
	if el == null:
		return 0.0
	if el is DcLoad:
		var ld: DcLoad = el as DcLoad
		if ld.d.kind == DcLoadData.Kind.MOTOR and rng.randf() < 0.5:
			fault = SystemFault.make(SystemFault.Kind.SEIZED)
		elif rng.randf() < 0.3:
			fault = SystemFault.make(SystemFault.Kind.SHORT, rng.randf_range(0.02, 0.2))
		else:
			fault = SystemFault.make(SystemFault.Kind.OPEN)
	elif el is DcLink:
		fault = SystemFault.make(SystemFault.Kind.SHORT, rng.randf_range(0.01, 0.1)) if rng.randf() < 0.25 else SystemFault.make(SystemFault.Kind.OPEN)
	elif el is DcBus:
		fault = SystemFault.make(SystemFault.Kind.SHORT, rng.randf_range(0.02, 0.3))
	elif el is DcSource:
		fault = SystemFault.make(SystemFault.Kind.DEGRADED, rng.randf_range(0.2, 0.7)) if rng.randf() < 0.6 else SystemFault.make(SystemFault.Kind.OPEN)
	if fault != null:
		el.add_fault(fault)
		_event({"type": "system_fault", "id": t.id, "fault": SystemFault.Kind.keys()[fault.kind], "pos": p})
	_incendiary(kind, el)
	return minf(e, t.hardness_j_per_m * 0.3)


## Pocisk zapalający w elemencie instalacji: zapłon w jego strefie (S7).
func _incendiary(kind: HitEvent.Kind, el: SystemElement) -> void:
	if kind == HitEvent.Kind.INCENDIARY and el != null and fm.systems != null and fm.systems.fire != null:
		fm.systems.fire.ignite(el.zone)


func _hole_event(h: Dictionary) -> void:
	var e: Dictionary = h.duplicate()
	e["type"] = "hole"
	_event(e)
