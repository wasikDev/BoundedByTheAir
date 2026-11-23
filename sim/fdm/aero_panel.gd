## Panel aerodynamiczny (strip theory) ze stanem przeciągnięcia.
##
## Liczy lokalny kąt natarcia z prędkości panelu względem powietrza
## (prędkość liniowa + kątowa samolotu + wiatr/podmuch), dodaje zaklinowanie,
## wychylenie steru i downwash, a współczynniki bierze z AirfoilData.
## Opływ przechodzi między gałęzią przylegającą i oderwaną z histerezą
## i opóźnieniem (`separation`), co daje asymetryczne przeciągnięcie
## i korkociąg, gdy jedno skrzydło przeciągnie się wcześniej.
class_name AeroPanel
extends RefCounted

const MIN_AIRSPEED: float = 0.5

var data: SurfaceData
## Osie panelu w układzie samolotu.
var normal: Vector3
var chord_dir: Vector3
var span_dir: Vector3
var area: float
## 0 = opływ przylegający, 1 = oderwany.
var separation: float = 0.0
var stalled: bool = false
## Ostatnie wartości (do debugowania, testów i przyrządów).
var alpha_deg: float = 0.0
var cl: float = 0.0
var cd: float = 0.0
var dynamic_pressure: float = 0.0
## Mnożniki uszkodzeń (M4): dziury zmniejszają CL i zwiększają CD.
var cl_factor: float = 1.0
var cd_extra: float = 0.0


func _init(p_data: SurfaceData) -> void:
	data = p_data
	normal = p_data.normal.normalized()
	chord_dir = (Vector3.FORWARD - normal * Vector3.FORWARD.dot(normal)).normalized()
	span_dir = chord_dir.cross(normal).normalized()
	area = p_data.area_m2()


## `v_panel`: prędkość panelu względem powietrza w układzie samolotu [m/s].
## `deflection_deg`: wychylenie steru (+ = krawędź spływu w dół).
## `downwash_alpha_deg`: kąt natarcia skrzydła dla downwashu na usterzeniu.
## Zwraca siłę w układzie samolotu; moment własny panelu (CM) w `out_moment`.
func compute(v_panel: Vector3, rho: float, deflection_deg: float, downwash_alpha_deg: float, dt: float, out_moment: Array[Vector3]) -> Vector3:
	out_moment[0] = Vector3.ZERO
	if data.kind == SurfaceData.Kind.BODY_DRAG:
		var speed: float = v_panel.length()
		dynamic_pressure = 0.5 * rho * speed * speed
		if speed < MIN_AIRSPEED:
			return Vector3.ZERO
		return -v_panel / speed * dynamic_pressure * data.drag_area_m2
	# Przepływ w płaszczyźnie profilu (bez składowej wzdłuż rozpiętości).
	var u: Vector3 = v_panel - span_dir * v_panel.dot(span_dir)
	var speed2: float = u.length_squared()
	if speed2 < MIN_AIRSPEED * MIN_AIRSPEED:
		dynamic_pressure = 0.0
		return Vector3.ZERO
	var speed: float = sqrt(speed2)
	var u_hat: Vector3 = u / speed
	var alpha_geom: float = rad_to_deg(atan2(-u.dot(normal), u.dot(chord_dir)))
	var alpha: float = alpha_geom + data.incidence_deg \
			+ data.control_effectiveness * deflection_deg \
			- data.downwash_factor * downwash_alpha_deg
	alpha = wrapf(alpha, -180.0, 180.0)
	alpha_deg = alpha
	_update_separation(alpha, speed, dt)
	var af: AirfoilData = data.airfoil
	var cl_att: float = Table1D.lookup(af.attached_alpha_deg, af.attached_cl, alpha)
	var cd_att: float = Table1D.lookup(af.attached_alpha_deg, af.attached_cd, alpha)
	var cm_att: float = Table1D.lookup(af.attached_alpha_deg, af.attached_cm, alpha)
	var cl_sep: float = Table1D.lookup(af.separated_alpha_deg, af.separated_cl, alpha)
	var cd_sep: float = Table1D.lookup(af.separated_alpha_deg, af.separated_cd, alpha)
	var cm_sep: float = Table1D.lookup(af.separated_alpha_deg, af.separated_cm, alpha)
	var s: float = separation
	cl = lerpf(cl_att, cl_sep, s) * cl_factor
	var cdi: float = cl_att * cl_att / (PI * data.oswald_e * data.aspect_ratio)
	cd = lerpf(cd_att + cdi, cd_sep, s) + cd_extra
	if data.control != SurfaceData.ControlSurface.NONE and data.control_max_deg > 0.0:
		cd += data.control_cd_full * absf(deflection_deg) / data.control_max_deg
	var cm: float = lerpf(cm_att, cm_sep, s)
	dynamic_pressure = 0.5 * rho * speed2
	var qs: float = dynamic_pressure * area
	var lift_dir: Vector3 = span_dir.cross(u_hat)
	out_moment[0] = span_dir * (cm * qs * data.chord_m)
	return lift_dir * (cl * qs) - u_hat * (cd * qs)


func _update_separation(alpha: float, speed: float, dt: float) -> void:
	var af: AirfoilData = data.airfoil
	if not stalled:
		if alpha > af.stall_alpha_deg or alpha < -af.negative_stall_alpha_deg:
			stalled = true
	elif absf(alpha) < af.reattach_alpha_deg:
		stalled = false
	var target: float = 1.0 if stalled else 0.0
	var tau: float = af.separation_lag_chords * data.chord_m / maxf(speed, 1.0)
	separation = target + (separation - target) * exp(-dt / maxf(tau, 1e-4))
