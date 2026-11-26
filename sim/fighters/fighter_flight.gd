## Lot myśliwca w modelu L1: punkt masowy z orientacją. Pilot (FighterPilot)
## zadaje żądane przyspieszenie poprzeczne `cmd_accel` (zakręt, ściągnięcie)
## i gaz; model ogranicza je obwiednią: przeciążenie ≤ g_limit i ≤ CLmax·q·S,
## kierunek siły nośnej zmienia się tylko przez przechylenie z ograniczoną
## prędkością (najpierw przechył, potem ściągnięcie — jak prawdziwy samolot).
## Opór: Cd0 + indukowany od rzeczywistego przeciążenia; ciąg P·η/V.
##
## Pozycje w układzie sceny (dzieci WorldOrigin); `base_alt_m` = wysokość
## originu sceny (floating origin), żeby liczyć gęstość powietrza.
class_name FighterFlight
extends RefCounted

const G: float = 9.80665

var data: FighterData
var position: Vector3 = Vector3.ZERO
var velocity: Vector3 = Vector3(0.0, 0.0, -120.0)
## Kierunek siły nośnej (oś „w górę” samolotu), prostopadły do prędkości.
var up: Vector3 = Vector3.UP
var base_alt_m: float = 0.0
## Polecenia pilota.
var cmd_accel: Vector3 = Vector3.ZERO
var throttle: float = 1.0
## Pilot pozwala na pchnięcie (ujemne g) zamiast przechylania na plecy.
var allow_push: bool = false
## Sprawność silnika (uszkodzenia): 1 = pełna moc, 0 = stoi.
var power_factor: float = 1.0
## false = samolot bez kontroli (pilot zabity, urwane skrzydło): korkociąg.
var controlled: bool = true
## Asymetria po utracie skrzydła/steru: stała prędkość obrotu [rad/s].
var spin_rate: float = 0.0

## Wyniki kroku.
var load_factor: float = 1.0
var alpha_rad: float = 0.0
var thrust_n: float = 0.0
var drag_n: float = 0.0


func _init(p_data: FighterData) -> void:
	data = p_data


func altitude() -> float:
	return base_alt_m + position.y


func speed() -> float:
	return velocity.length()


func indicated_airspeed() -> float:
	return speed() * sqrt(ISA.density(maxf(altitude(), 0.0)) / ISA.density(0.0))


## Kierunek lotu (jednostkowy).
func forward() -> Vector3:
	var v: float = velocity.length()
	return velocity / v if v > 0.1 else Vector3.FORWARD


## Orientacja płatowca: -Z wzdłuż osi kadłuba (prędkość + kąt natarcia),
## +Y = w górę samolotu.
func basis() -> Basis:
	var f: Vector3 = forward()
	var u: Vector3 = (up - f * f.dot(up))
	if u.length_squared() < 1e-6:
		u = Vector3.UP if absf(f.y) < 0.95 else Vector3.BACK
	var b: Basis = Basis.looking_at(f, u.normalized())
	# Nos uniesiony o kąt natarcia względem toru lotu.
	return b * Basis(Vector3.RIGHT, alpha_rad)


## Oś kadłuba w świecie (uniesiona o kąt natarcia nad torem lotu).
func nose() -> Vector3:
	return -basis().z


## Linia strzału: uproszczenie L1 — lufy zgrane z torem lotu (zbieżność
## ustawiona na typowy kąt natarcia w walce), więc pociski lecą wzdłuż
## wektora prędkości. FighterNode obraca węzły luf o -alpha.
func gun_line() -> Vector3:
	return forward()


## Najkrótszy promień zakrętu przy tej prędkości [m] (do planowania pilota).
func max_lateral_accel() -> float:
	var q: float = 0.5 * ISA.density(maxf(altitude(), 0.0)) * velocity.length_squared()
	var n_aero: float = q * data.wing_area_m2 * data.cl_max / (data.mass_kg * G)
	return minf(n_aero, data.g_limit) * G


func step(dt: float) -> void:
	var v: float = maxf(velocity.length(), 1.0)
	var f: Vector3 = velocity / v
	var alt: float = maxf(altitude(), 0.0)
	var rho: float = ISA.density(alt)
	var q: float = 0.5 * rho * v * v
	var s: float = data.wing_area_m2
	var m: float = data.mass_kg
	var gvec: Vector3 = Vector3(0.0, -G, 0.0)
	var n_pos: float = minf(q * s * data.cl_max / (m * G), data.g_limit)
	var n_neg: float = minf(q * s * data.cl_max * 0.6 / (m * G), data.g_limit_neg)

	# Siła nośna potrzebna do zadanego przyspieszenia poprzecznego (+ kompensacja
	# składowej ciężaru prostopadłej do toru).
	var g_perp: Vector3 = gvec - f * f.dot(gvec)
	var want: Vector3
	if controlled:
		var a_perp: Vector3 = cmd_accel - f * f.dot(cmd_accel)
		want = a_perp - g_perp
	else:
		want = up * G * 0.6

	# Przechylenie: oś „w górę” obraca się wokół toru lotu ku żądanej sile nośnej.
	var u: Vector3 = up - f * f.dot(up)
	u = u.normalized() if u.length_squared() > 1e-6 else (Vector3.UP - f * f.y).normalized()
	var roll_max: float = deg_to_rad(data.roll_rate_deg_s) * dt
	if controlled and want.length() > 0.3 * G:
		var w: Vector3 = want.normalized()
		var ang: float = u.signed_angle_to(w, f)
		# Siła potrzebna „pod siebie”: pchnięcie drążka (ujemne g, do g_limit_neg)
		# zamiast półbeczki — tak 109 nurkowały pod bombowiec po ataku czołowym.
		if allow_push and absf(ang) > PI * 0.75:
			ang = u.signed_angle_to(-w, f)
		u = u.rotated(f, clampf(ang, -roll_max, roll_max))
	elif not controlled:
		u = u.rotated(f, spin_rate * dt)
	up = u
	var lift_a: float = want.dot(u)
	# Dopóki przechył nie jest bliski żądanemu, pilot nie ciągnie mocno
	# (najpierw przechylenie, potem ściągnięcie): ~1 g + zapas.
	if controlled and want.length() > 0.3 * G and u.angle_to(want) > 0.5 and u.angle_to(-want) > 0.5:
		lift_a = minf(lift_a, maxf((-g_perp).dot(u), 0.0) + 0.5 * G)
	lift_a = clampf(lift_a, -n_neg * G, n_pos * G)
	if not controlled:
		lift_a = clampf(lift_a, 0.0, 2.0 * G)
	load_factor = lift_a / G

	var cl: float = lift_a * m / maxf(q * s, 1.0)
	alpha_rad = clampf(cl / data.cl_alpha, -0.15, 0.3)
	var cd: float = data.cd0 + cl * cl / (PI * data.aspect_ratio() * data.oswald_e)
	if not controlled:
		cd += 0.05  # koziołkowanie, urwane części
	drag_n = q * s * cd
	var p: float = data.power_at(alt) * clampf(throttle, 0.0, 1.0) * power_factor
	thrust_n = minf(p * data.prop_eta / v, data.static_thrust_n * clampf(throttle, 0.0, 1.0) * power_factor)

	var a: Vector3 = f * (thrust_n - drag_n) / m + u * lift_a + gvec
	velocity += a * dt
	position += velocity * dt
