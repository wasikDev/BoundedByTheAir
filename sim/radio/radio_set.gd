## Radiostacja łącznikowa B-17G (stanowisko radiooperatora): odbiornik
## BC-348, nadajnik BC-375 z zespołami strojenia TU-5..TU-9, skrzynka
## strojenia anteny BC-306 i zasilacz (przetwornica 28 V). Czysta logika:
## stan pokręteł i przełączników oraz odczyty mierników, bez grafiki
## (tę robi nodes/radio/radio_room.gd).
##
## Uproszczony model: nadajnik pracuje na częstotliwości wybranego zespołu
## strojenia (TU można przestroić tylko po zwolnieniu blokady). Prąd anteny
## jest największy, gdy obwód anteny dostrojono do częstotliwości nadajnika
## (rezonans), a prąd anodowy stopnia mocy spada w rezonansie ("dip"),
## jak przy strojeniu prawdziwego BC-375. HIST-TODO: krzywe z TM 11-227.
class_name RadioSet
extends RefCounted

enum Kind { KNOB, SELECTOR, TOGGLE, BUTTON }


## Element sterujący: wartość 0..1 (KNOB), 0..steps-1 (SELECTOR), 0/1
## (TOGGLE, BUTTON). Kąty obrotu gałki (stopnie, + zgodnie z zegarem)
## odpowiadają podziałkom na panelach (tools/gen_radio_panels.py).
class Knob:
	extends RefCounted
	var id: StringName
	var title: String
	var kind: Kind
	var steps: int = 0
	var value: float = 0.0
	var angle_min_deg: float = -140.0
	var angle_max_deg: float = 140.0
	## Opisy położeń przełącznika wielopozycyjnego (do podpowiedzi).
	var labels: PackedStringArray = PackedStringArray()

	func _init(p_id: StringName, p_title: String, p_kind: Kind, p_value: float = 0.0) -> void:
		id = p_id
		title = p_title
		kind = p_kind
		value = p_value

	## Ułamek zakresu 0..1 (do obrotu gałki).
	func fraction() -> float:
		match kind:
			Kind.SELECTOR:
				return value / maxf(steps - 1, 1)
			_:
				return clampf(value, 0.0, 1.0)

	func angle_deg() -> float:
		return lerpf(angle_min_deg, angle_max_deg, fraction())


## Zespoły strojenia nadajnika: nazwa i zakres [kc] (TM 11-227).
const TUNING_UNITS: Array = [["TU-5-B", 1500.0, 3000.0], ["TU-6-B", 3000.0, 4500.0], ["TU-7-B", 4500.0, 6200.0],
		["TU-8-B", 6200.0, 7700.0], ["TU-9-B", 7700.0, 10000.0]]
## Zakresy odbiornika BC-348 [kc].
const RX_BANDS: Array = [[200.0, 500.0], [1500.0, 3500.0], [3500.0, 6000.0], [6000.0, 9500.0],
		[9500.0, 13500.0], [13500.0, 18000.0]]
## Zakres strojenia obwodu anteny [kc] i szerokość rezonansu.
const ANT_MIN_KC: float = 1500.0
const ANT_MAX_KC: float = 10000.0
const ANT_RESONANCE_KC: float = 250.0
const MAX_ANT_AMPS: float = 4.0

var controls: Array[Knob] = []
var _by_id: Dictionary = {}


func _init() -> void:
	for i: int in TUNING_UNITS.size():
		var tu: String = TUNING_UNITS[i][0]
		_add(Knob.new(StringName("tu_tune_%d" % i), "Strojenie %s" % tu, Kind.KNOB, 0.5))
		_add(Knob.new(StringName("tu_lock_%d" % i), "Blokada %s" % tu, Kind.TOGGLE, 1.0))
		if i < 4:
			_add_selector(StringName("tu_coupling_%d" % i), "Sprzężenie anteny %s" % tu, ["1", "2", "3", "4"], -90.0, 90.0, 1)
	_add(Knob.new(&"rx_volume", "Głośność odbiornika", Kind.KNOB, 0.6))
	_add(Knob.new(&"rx_tune", "Strojenie odbiornika", Kind.KNOB, 0.3))
	_add_selector(&"rx_band", "Zakres odbiornika", ["200-500 kc", "1,5-3,5 Mc", "3,5-6 Mc", "6-9,5 Mc", "9,5-13,5 Mc",
			"13,5-18 Mc"], -100.0, 100.0, 2)
	_add(Knob.new(&"rx_bfo", "Generator dudnień (BFO)", Kind.TOGGLE, 0.0))
	_add(Knob.new(&"rx_avc", "Automatyczna regulacja wzmocnienia (AVC)", Kind.TOGGLE, 1.0))
	var tu_names: PackedStringArray = PackedStringArray()
	for tu: Array in TUNING_UNITS:
		tu_names.append(tu[0])
	_add_selector(&"tx_channel", "Zespół strojenia nadajnika", tu_names, -100.0, 100.0, 1)
	_add_selector(&"tx_emission", "Rodzaj emisji", ["CW (telegrafia)", "TONE (ton)", "VOICE (fonia)"], -60.0, 60.0, 0)
	_add(Knob.new(&"tx_power", "Moc nadajnika", Kind.KNOB, 0.0))
	_add(Knob.new(&"ant_tune", "Strojenie anteny", Kind.KNOB, 0.2))
	_add_selector(&"ant_select", "Antena", ["stała (FIXED)", "wypuszczana (TRAILING)"], -60.0, 60.0, 0)
	for sw: Array in [["sw_interphone", "Interkom"], ["sw_liaison", "Nadajnik łącznikowy"],
			["sw_receiver", "Odbiornik"], ["sw_dynamotor", "Przetwornica (zasilanie)"],
			["sw_command", "Radiostacja dowódcza"], ["sw_iff", "IFF"], ["sw_compass", "Radiokompas"],
			["sw_lights", "Oświetlenie paneli"]]:
		_add(Knob.new(StringName(sw[0]), sw[1], Kind.TOGGLE, 1.0 if sw[0] in ["sw_interphone", "sw_lights"] else 0.0))
	_add(Knob.new(&"key", "Klucz telegraficzny", Kind.BUTTON, 0.0))
	_add(Knob.new(&"interphone_volume", "Głośność interkomu", Kind.KNOB, 0.7))


func _add(c: Knob) -> void:
	controls.append(c)
	_by_id[c.id] = c


func _add_selector(id: StringName, title: String, labels: Array, a0: float, a1: float, value: int) -> void:
	var c: Knob = Knob.new(id, title, Kind.SELECTOR, value)
	c.steps = labels.size()
	c.labels = PackedStringArray(labels)
	c.angle_min_deg = a0
	c.angle_max_deg = a1
	_add(c)


func control(id: StringName) -> Knob:
	return _by_id.get(id) as Knob


func index_of(id: StringName) -> int:
	return controls.find(_by_id.get(id))


func value(id: StringName) -> float:
	return (_by_id[id] as Knob).value


func is_on(id: StringName) -> bool:
	return value(id) > 0.5


## Ustawia wartość z ograniczeniem do zakresu; strojenia TU tylko po
## zwolnieniu blokady. Zwraca true, gdy wartość się zmieniła.
func set_value(id: StringName, v: float) -> bool:
	var c: Knob = _by_id[id]
	if String(id).begins_with("tu_tune_") and is_on(StringName("tu_lock_" + String(id).trim_prefix("tu_tune_"))):
		return false
	var nv: float = v
	match c.kind:
		Kind.SELECTOR:
			nv = clampf(roundf(v), 0.0, c.steps - 1)
		Kind.TOGGLE, Kind.BUTTON:
			nv = 1.0 if v > 0.5 else 0.0
		_:
			nv = clampf(v, 0.0, 1.0)
	if is_equal_approx(nv, c.value):
		return false
	c.value = nv
	return true


## Krok gałki: przełącznik o jedno położenie, pokrętło o `knob_step`.
func nudge(id: StringName, direction: int, knob_step: float = 0.01) -> bool:
	var c: Knob = _by_id[id]
	match c.kind:
		Kind.SELECTOR:
			return set_value(id, c.value + direction)
		Kind.KNOB:
			return set_value(id, c.value + direction * knob_step)
	return false


## Szyna radiowa 24 V pod napięciem (AircraftNode._couple_stations);
## true bez instalacji pokładowej.
var bus_powered: bool = true


func powered() -> bool:
	return is_on(&"sw_dynamotor") and bus_powered


func receiver_on() -> bool:
	return powered() and is_on(&"sw_receiver")


func transmitter_on() -> bool:
	return powered() and is_on(&"sw_liaison") and value(&"tx_power") > 0.02


func rx_frequency_kc() -> float:
	var band: Array = RX_BANDS[int(value(&"rx_band"))]
	return lerpf(band[0], band[1], value(&"rx_tune"))


## Częstotliwość zespołu strojenia `unit` (0..4) wg jego gałki.
func tu_frequency_kc(unit: int) -> float:
	var tu: Array = TUNING_UNITS[unit]
	return lerpf(tu[1], tu[2], value(StringName("tu_tune_%d" % unit)))


func tx_frequency_kc() -> float:
	return tu_frequency_kc(int(value(&"tx_channel")))


func antenna_frequency_kc() -> float:
	return lerpf(ANT_MIN_KC, ANT_MAX_KC, value(&"ant_tune"))


## Dopasowanie anteny 0..1: rezonans obwodu anteny i sprawność anteny
## (wypuszczana lepsza na niskich częstotliwościach, stała na wysokich).
func antenna_match() -> float:
	var f: float = tx_frequency_kc()
	var d: float = (antenna_frequency_kc() - f) / ANT_RESONANCE_KC
	var trailing: bool = value(&"ant_select") > 0.5
	var eff: float = (1.0 if f < 5000.0 else 0.7) if trailing else (0.7 if f < 5000.0 else 1.0)
	return exp(-d * d) * eff


## Nośna: telegrafia i ton tylko przy wciśniętym kluczu, fonia stale (nośna
## niemodulowana ~60%).
func carrier() -> float:
	if not transmitter_on():
		return 0.0
	if int(value(&"tx_emission")) == 2:
		return 0.6
	return 1.0 if is_on(&"key") else 0.0


func antenna_current_a() -> float:
	return MAX_ANT_AMPS * carrier() * value(&"tx_power") * antenna_match()


## Prąd anodowy stopnia mocy [mA]: spoczynkowy po włączeniu, przy nadawaniu
## wysoki poza rezonansem i niższy w rezonansie anteny.
func pa_plate_ma() -> float:
	if not transmitter_on():
		return 0.0
	return 40.0 + 160.0 * carrier() * value(&"tx_power") * (1.0 - 0.55 * antenna_match())


## Tekst wartości do podpowiedzi przy celowniku.
func value_text(c: Knob) -> String:
	match c.kind:
		Kind.SELECTOR:
			return c.labels[int(c.value)]
		Kind.TOGGLE:
			if String(c.id).begins_with("tu_lock_"):
				return "ZABLOKOWANE" if c.value > 0.5 else "ODBLOKOWANE"
			return "WŁ" if c.value > 0.5 else "WYŁ"
		Kind.BUTTON:
			return "NADAJE" if c.value > 0.5 else ""
	var id: String = String(c.id)
	if id == "rx_tune":
		return "%.0f kc" % rx_frequency_kc()
	if id.begins_with("tu_tune_"):
		var s: String = "%.0f kc" % tu_frequency_kc(id.trim_prefix("tu_tune_").to_int())
		return s + ("  (zablokowane)" if is_on(StringName("tu_lock_" + id.trim_prefix("tu_tune_"))) else "")
	if id == "ant_tune":
		return "%.0f kc" % antenna_frequency_kc()
	return "%.0f%%" % (c.value * 100.0)
