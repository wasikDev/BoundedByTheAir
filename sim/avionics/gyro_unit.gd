## Żyroskop przyrządu (docs/AIRFRAME.md §2.2): wirnik napędzany
## podciśnieniem albo prądem, stawianie (erection) do prawdziwej pionowej,
## dryf i wywrócenie przy przekroczeniu granic. Wskazanie = prawda + błąd
## wewnętrzny; błąd rośnie, gdy wirnik zwalnia, a stawianie słabnie.
##
## Aretowanie (`caged`): horyzont pokazuje poziom względem samolotu, a po
## odaretowaniu żyroskop „zapamiętuje” położenie samolotu z tej chwili —
## zaaretowany w przechyleniu horyzont kłamie, dopóki się nie postawi.
class_name GyroUnit
extends RefCounted

enum Kind { ATTITUDE, HEADING, TURN }

var kind: Kind
var d: AvionicsData
## Obroty wirnika 0..1 i napęd 0..1 (z podciśnienia albo napięcia).
var spin: float = 1.0
var drive: float = 1.0
## Błąd wskazania [deg]: pochylenie, przechylenie (ATTITUDE), kurs (HEADING).
var err_pitch: float = 0.0
var err_bank: float = 0.0
var err_heading: float = 0.0
var tumbled: bool = false
var caged: bool = false
## Mechanizm: SEIZED (wirnik stoi), DEGRADED(k) — większy dryf.
var seized: bool = false
var degraded: float = 1.0
## Wskazania po kroku.
var pitch: float = 0.0
var bank: float = 0.0
var heading: float = 0.0
var rate: float = 0.0
var _rng: RandomNumberGenerator = RandomNumberGenerator.new()
var _tumble_w: Vector3 = Vector3.ZERO
var _was_caged: bool = false
var _last_th: float = NAN


func _init(p_kind: Kind, p_data: AvionicsData, p_seed: int) -> void:
	kind = p_kind
	d = p_data
	_rng.seed = p_seed


## Prawdziwe położenie samolotu [deg] i prędkość zakrętu (jednostki
## zakrętomierza). Zwraca nic; wyniki w pitch/bank/heading/rate.
func step(dt: float, true_pitch: float, true_bank: float, true_heading: float, true_rate: float) -> void:
	var target: float = 0.0 if seized else clampf(drive, 0.0, 1.0)
	var tau: float = d.gyro_spin_up_s if target > spin else d.gyro_spin_down_s
	if seized:
		tau = 3.0
	spin += (target - spin) * clampf(dt / tau, 0.0, 1.0)
	# Słaby wirnik: stawianie proporcjonalne do obrotów, dryf odwrotnie.
	var eff: float = clampf((spin - 0.25) / 0.75, 0.0, 1.0)
	var drift_k: float = (1.0 + 30.0 * (1.0 - eff) * (1.0 - eff)) / maxf(degraded, 0.05)
	match kind:
		Kind.ATTITUDE:
			_step_attitude(dt, true_pitch, true_bank, eff, drift_k)
		Kind.HEADING:
			_step_heading(dt, true_pitch, true_bank, true_heading, eff, drift_k)
		Kind.TURN:
			# Czułość zakrętomierza ∝ moment pędu wirnika.
			rate = true_rate * spin
	_was_caged = caged


func _step_attitude(dt: float, tp: float, tb: float, eff: float, drift_k: float) -> void:
	if caged:
		err_pitch = -tp
		err_bank = -tb
		tumbled = false
	elif _was_caged:
		pass  # błąd zostaje: żyroskop „pamięta” samolot z chwili odaretowania
	if not caged and not tumbled and spin > 0.3 and (absf(tp) > d.attitude_tumble_pitch_deg or absf(tb) > d.attitude_tumble_bank_deg):
		tumbled = true
		_tumble_w = Vector3(_rng.randf_range(-40.0, 40.0), _rng.randf_range(-90.0, 90.0), 0.0)
	if tumbled:
		# Wywrócony: tarcza obraca się i chwieje, aż wirnik zwolni albo pilot zaaretuje.
		err_pitch += _tumble_w.x * spin * dt
		err_bank += _tumble_w.y * spin * dt
		_tumble_w *= exp(-dt / 40.0)
	elif not caged:
		var erect: float = d.attitude_erection_deg_s * eff * dt
		err_pitch = move_toward(err_pitch, 0.0, erect) + _rng.randfn(0.0, 0.004 * drift_k) * sqrt(dt * 120.0)
		err_bank = move_toward(err_bank, 0.0, erect) + _rng.randfn(0.0, 0.004 * drift_k) * sqrt(dt * 120.0)
		# Wirnik staje: rama opada na ograniczniki (przechył i nos w dół).
		var sag: float = (1.0 - eff) * (1.0 - eff)
		err_bank += (25.0 - tb - err_bank) * sag * 0.02 * dt
		err_pitch += (-12.0 - tp - err_pitch) * sag * 0.02 * dt
	pitch = clampf(tp + err_pitch, -80.0, 80.0)
	bank = wrapf(tb + err_bank, -180.0, 180.0)


func _step_heading(dt: float, tp: float, tb: float, th: float, eff: float, drift_k: float) -> void:
	if not caged and spin > 0.3 and (absf(tp) > d.heading_tumble_deg or absf(tb) > d.heading_tumble_deg):
		if not tumbled:
			_tumble_w = Vector3(0.0, 0.0, _rng.randf_range(-60.0, 60.0))
		tumbled = true
	if caged:
		# Zaaretowana tarcza stoi; pilot ustawia kurs pokrętłem (set_heading).
		err_heading = wrapf(heading - th, -180.0, 180.0)
		tumbled = false
	elif tumbled:
		err_heading += _tumble_w.z * spin * dt
		_tumble_w *= exp(-dt / 30.0)
	else:
		err_heading += d.heading_drift_deg_s * drift_k * dt + _rng.randfn(0.0, 0.003 * drift_k) * sqrt(dt * 120.0)
		# Bez obrotów tarcza „ciągnie się” za samolotem (tarcie łożysk).
		var dh: float = 0.0 if is_nan(_last_th) else wrapf(th - _last_th, -180.0, 180.0)
		err_heading -= (1.0 - eff) * (1.0 - eff) * dh * 0.8
	heading = wrapf(th + err_heading, 0.0, 360.0)
	_last_th = th


## Pokrętło ustawiania żyrobusoli (tylko zaaretowana) albo reset błędu.
func set_heading(value_deg: float) -> void:
	heading = wrapf(value_deg, 0.0, 360.0)
