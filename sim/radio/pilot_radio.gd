## Pulpit radiowy pilotów pod sufitem kokpitu (model R96, węzeł Sufit):
## skrzynka radiokompasu SCR-269 (CONTROL, BAND, AUDIO, wskaźnik strojenia
## TUNER i miernik sygnału LOOP) oraz skrzynka trzech odbiorników radiostacji
## dowódczej SCR-274N (TUNING 1-3 z tarczami RADIO 1-3, CW, MCW, RECEIVER,
## VOLUME, TEL.). Wartości pokręteł w SystemControls ("radio/adf_*",
## "radio/cmd_*", elementy kokpitu z tools/gen_cockpit.py), tu tylko
## obliczenia bez stanu (FlightInstruments, FoleyAudio, AircraftNode).
## HIST-TODO: zakresy i opisy pokręteł wg AN 01-20EF-1 (model ma
## interpretację nieczytelnych szczegółów referencji, Dla_Claude.md R96).
class_name PilotRadio
extends RefCounted

enum AdfMode { OFF, COMP, ANT, LOOP }

## Zakresy radiokompasu [kc] (przełącznik BAND).
const ADF_BANDS: Array = [[100.0, 200.0], [200.0, 410.0], [410.0, 850.0]]
## Radiolatarnia (RadioSet.RX_STATIONS[0], 330 kc): radiokompas nastrojony
## na nią na stałe (model nie ma korby strojenia radiokompasu).
const BEACON_STATION: int = 0
## Zasięg radiolatarni [m]: sygnał maleje liniowo do zera.
const BEACON_RANGE_M: float = 400000.0
## Czułość samej ramy (tryb LOOP) względem anteny.
const LOOP_GAIN: float = 0.5
## Ton modulacji znaku radiolatarni (MCW) [Hz]; z generatorem dudnień (CW)
## słychać ton dudnień RadioSet.BFO_TONE_HZ.
const MCW_TONE_HZ: float = 1020.0
## Zakresy odbiorników dowódczych BC-453/454/455 [kc] (TUNING 1-3).
const CMD_BANDS: Array = [[190.0, 550.0], [3000.0, 6000.0], [6000.0, 9100.0]]
## Odbiorniki dowódcze mają szersze pasmo niż odbiornik łącznikowy (strojenie
## korbką z kokpitu), mnożnik szerokości RadioSet.station_signal.
const CMD_BANDWIDTH_GAIN: float = 4.0

const DEFAULTS: Dictionary = {
	"radio/adf_mode": 1.0, "radio/adf_band": 1.0, "radio/adf_audio": 0.5,
	"radio/cmd_rx": 1.0, "radio/cmd_cw": 0.0, "radio/cmd_mcw": 1.0, "radio/cmd_tel": 1.0,
	"radio/cmd_volume": 0.6,
	# Odbiorniki nastrojone na radiolatarnię, bazę skrzydła i kontrolę lotów.
	"radio/cmd_tune_1": 0.3889, "radio/cmd_tune_2": 0.5317, "radio/cmd_tune_3": 0.1419,
}


static func get_value(sc: SystemControls, id: String) -> float:
	var d: float = float(DEFAULTS.get(id, 0.0))
	return sc.get_value(StringName(id), d) if sc != null else d


static func adf_mode(sc: SystemControls) -> int:
	return clampi(roundi(get_value(sc, "radio/adf_mode")), 0, 3)


static func adf_band(sc: SystemControls) -> int:
	return clampi(roundi(get_value(sc, "radio/adf_band")), 0, ADF_BANDS.size() - 1)


static func beacon_kc() -> float:
	return float(RadioSet.RX_STATIONS[BEACON_STATION][1])


## Częstotliwość na wskaźniku TUNER: radiolatarnia, gdy w zakresie, inaczej
## środek zakresu.
static func adf_tuner_kc(band: int) -> float:
	var b: Array = ADF_BANDS[band]
	var f: float = beacon_kc()
	return f if f >= float(b[0]) and f <= float(b[1]) else 0.5 * (float(b[0]) + float(b[1]))


## Położenie wskaźnika strojenia w zakresie 0..1.
static func adf_tuner_fraction(band: int) -> float:
	var b: Array = ADF_BANDS[band]
	return inverse_lerp(float(b[0]), float(b[1]), adf_tuner_kc(band))


## Sygnał radiolatarni 0..1 (miernik LOOP): radiokompas zasilony, nie OFF,
## zakres z radiolatarnią, spadek z odległością.
static func adf_signal(mode: int, band: int, powered: bool, distance_m: float) -> float:
	if not powered or mode == AdfMode.OFF:
		return 0.0
	var b: Array = ADF_BANDS[band]
	if beacon_kc() < float(b[0]) or beacon_kc() > float(b[1]):
		return 0.0
	var s: float = float(RadioSet.RX_STATIONS[BEACON_STATION][2]) * clampf(1.0 - distance_m / BEACON_RANGE_M, 0.0, 1.0)
	# Sama rama (LOOP) jest mniej czuła niż antena z ramą (COMP) i antena (ANT).
	return s * (LOOP_GAIN if mode == AdfMode.LOOP else 1.0)


## Wskazówka radiokompasu nadąża za radiolatarnią tylko w trybie COMP
## z sygnałem; ANT (sam odsłuch) i LOOP (ręczna rama) jej nie ruszają.
static func adf_points(mode: int, sgl: float) -> bool:
	return mode == AdfMode.COMP and sgl > 0.05


static func cmd_frequency_kc(unit: int, tune: float) -> float:
	var b: Array = CMD_BANDS[unit]
	return lerpf(float(b[0]), float(b[1]), clampf(tune, 0.0, 1.0))


## Najmocniejsza stacja w trzech odbiornikach: [sygnał, stacja (RX_STATIONS
## albo -1), odstrojenie kc].
static func cmd_best(sc: SystemControls) -> Array:
	var best: Array = [0.0, -1, 0.0]
	for u: int in CMD_BANDS.size():
		var f: float = cmd_frequency_kc(u, get_value(sc, "radio/cmd_tune_%d" % (u + 1)))
		for i: int in RadioSet.RX_STATIONS.size():
			var st_f: float = float(RadioSet.RX_STATIONS[i][1])
			var b: Array = CMD_BANDS[u]
			if st_f < float(b[0]) or st_f > float(b[1]):
				continue
			# Szersze pasmo: odstrojenie dzielone przez CMD_BANDWIDTH_GAIN.
			var s: float = RadioSet.station_signal(st_f + (f - st_f) / CMD_BANDWIDTH_GAIN, i)
			if s > float(best[0]):
				best = [s, i, (f - st_f) / CMD_BANDWIDTH_GAIN]
	if float(best[0]) <= 0.02:
		best[1] = -1
	return best


## Poziomy w słuchawkach pilotów (jak RadioSet.rx_audio): radiokompas
## (AUDIO, znak radiolatarni słyszalny w ANT, LOOP i COMP) i odbiorniki
## dowódcze (RECEIVER, VOLUME; CW = generator dudnień do telegrafii, MCW =
## odsłuch modulowanych: fonia i znak radiolatarni). TEL. wyłączony = cisza.
## `command_powered`: radiostacja dowódcza ma prąd (RADIO w kokpicie).
static func headset(sc: SystemControls, adf_sig: float, command_powered: bool) -> Dictionary:
	var out: Dictionary = {"noise": 0.0, "tone": 0.0, "voice": 0.0, "tone_hz": MCW_TONE_HZ, "station": -1}
	if get_value(sc, "radio/cmd_tel") < 0.5:
		return out
	var adf_vol: float = get_value(sc, "radio/adf_audio")
	if adf_sig > 0.0:
		out.noise = 0.15 * adf_vol
		out.tone = adf_vol * adf_sig
		out.station = BEACON_STATION
	if not command_powered or get_value(sc, "radio/cmd_rx") < 0.5:
		return out
	var vol: float = get_value(sc, "radio/cmd_volume")
	var cw: bool = get_value(sc, "radio/cmd_cw") >= 0.5
	var mcw: bool = get_value(sc, "radio/cmd_mcw") >= 0.5
	var best: Array = cmd_best(sc)
	var sgl: float = float(best[0])
	out.noise = maxf(float(out.noise), vol * 0.3 * (1.0 - 0.7 * smoothstep(0.05, 0.6, sgl)))
	var st: int = int(best[1])
	if st < 0 or vol * sgl <= float(out.tone):
		return out
	var lvl: float = vol * smoothstep(0.02, 0.4, sgl)
	if String(RadioSet.RX_STATIONS[st][3]) == "CW":
		# Fala ciągła słyszalna z generatorem dudnień (CW); radiolatarnia
		# kluczuje modulowany ton, więc słychać ją też na MCW.
		if cw or (mcw and st == BEACON_STATION):
			out.tone = lvl
			out.station = st
			out.tone_hz = clampf(RadioSet.BFO_TONE_HZ + float(best[2]) * 1000.0, 200.0, 3000.0) if cw else MCW_TONE_HZ
	elif mcw:
		out.voice = lvl * (0.4 if cw else 1.0)
		out.station = st
	return out
