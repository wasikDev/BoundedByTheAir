## Awionika samolotu (docs/AIRFRAME.md §1–2): instalacja Pitota i statyki,
## żyroskopy, zasilanie przyrządów. Tarcze są w CockpitData; tu tylko to,
## czego tarcza nie wie: skąd bierze sygnał i jak się psuje.
class_name AvionicsData
extends SimData

@export_group("Pitot i statyka")
## Głowica Pitota i porty statyczne (układ samolotu) — do trafień.
@export var pitot_position: Vector3 = Vector3(-1.0, -0.6, -7.0)
@export var static_positions: PackedVector3Array = PackedVector3Array([Vector3(-1.1, 0.0, -6.0), Vector3(1.1, 0.0, -6.0)])
## Przewody od głowicy do tablicy: punkty trasy (trafienie w pobliżu = przecięcie).
@export var pitot_line_route: PackedVector3Array = PackedVector3Array([Vector3(-0.6, -0.5, -6.5), Vector3(-0.4, 0.2, -5.6)])
@export var static_line_route: PackedVector3Array = PackedVector3Array([Vector3(-0.9, -0.1, -6.0), Vector3(-0.4, 0.2, -5.6)])
## Stała czasowa przewodu [s] (objętość przewodu i obudów / przewodność).
@export var line_tau_s: float = 0.08
## Otwór odwadniający Pitota: przewodność względem wlotu (zatkany wlot
## + otwarty odwadniacz = ciśnienie spada do statycznego).
@export var drain_ratio: float = 0.05
## Oblodzenie: tempo narastania [1/s] przy wilgotności 1 i temp. < 0 °C,
## topnienie z grzałką [1/s]. Grzałka: obciążenie instalacji DC.
@export var icing_rate: float = 0.02
@export var heater_melt_rate: float = 0.05
@export var pitot_heater: StringName = &"elec/pitot_heat"
## Szyna zasilająca przyrządy elektryczne (temp. oleju, powietrza).
@export var instrument_bus: StringName = &"elec/main"
@export var min_power_v: float = 18.0
@export_group("Żyroskopy")
## Podciśnienie znamionowe [inHg] i minimalne do pełnych obrotów.
@export var suction_nominal_inhg: float = 4.0
@export var suction_min_inhg: float = 3.5
## Czas rozpędzania i wybiegu wirnika [s] (HIST-TODO: AN 5736, AN 5735).
@export var gyro_spin_up_s: float = 120.0
@export var gyro_spin_down_s: float = 420.0
## Stawianie horyzontu [deg/s] przy pełnych obrotach.
@export var attitude_erection_deg_s: float = 0.15
## Granice wywrócenia [deg]: horyzont (pochylenie, przechylenie), żyrobusola.
@export var attitude_tumble_pitch_deg: float = 60.0
@export var attitude_tumble_bank_deg: float = 100.0
@export var heading_tumble_deg: float = 55.0
## Dryf żyrobusoli [deg/s] przy pełnych obrotach (ok. 3°/15 min).
@export var heading_drift_deg_s: float = 0.0033
@export_group("Podciśnienie")
## Przewód podciśnienia od pomp do żyroskopów (trafienie = przeciek).
@export var vacuum_line_route: PackedVector3Array = PackedVector3Array([Vector3(-1.5, 0.0, -3.5), Vector3(-0.5, 0.3, -5.4)])
@export_group("Trafienia")
## Promień przewodu dla trafień [m].
@export var line_hit_radius_m: float = 0.05
@export var seed: int = 1


func validate() -> PackedStringArray:
	var errors: PackedStringArray = super.validate()
	_require_positive(errors, _label(), "line_tau_s", line_tau_s)
	_require_positive(errors, _label(), "gyro_spin_up_s", gyro_spin_up_s)
	_require_positive(errors, _label(), "gyro_spin_down_s", gyro_spin_down_s)
	if suction_min_inhg > suction_nominal_inhg:
		errors.append("%s: suction_min_inhg > suction_nominal_inhg" % _label())
	return errors
