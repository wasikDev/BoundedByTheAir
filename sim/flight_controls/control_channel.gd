## Kanał sterowania linkami (docs/AIRFRAME.md §5.2): pętla dwóch gałęzi
## linek, luz, zakleszczenie i równowaga momentów na zawiasie każdej
## powierzchni:
##
##     k (δ_cmd − δ) + q S c (Ch_α α + Ch_δ δ + Ch_t δ_tab) = 0
##
## Sprawne linki są sztywne (δ = δ_cmd, jak dotąd w FDM). Postrzępione mają
## skończoną sztywność, przecięta gałąź nie ciągnie w swoją stronę, a ster
## z przeciętymi obiema pływa w położeniu zerowego momentu — które
## przesuwa klapka trymu (lot „na trymie” przy przeciętych linkach).
class_name ControlChannel
extends RefCounted

## Sztywność linek sprawnych [N m/deg na m³ q-objętości] — tylko dla
## postrzępionych (health < 1): k = K_FRAYED · health · S · c · 1000.
const K_FRAYED: float = 2.0
const TAU_CONNECTED_S: float = 0.05
const TAU_FLOATING_S: float = 0.3
## Moment na zawiasie, przy którym pęka postrzępiona linka [N m].
const CABLE_LIMIT_NM: float = 6000.0

var d: ControlChannelData
var run_pos: ControlCable
var run_neg: ControlCable
## Indeksy paneli FDM i znak „gałąź +” na każdym (δ = znak · x).
var panel_indices: PackedInt32Array = PackedInt32Array()
var signs: PackedFloat32Array = PackedFloat32Array()
## Stan powierzchni: wychylenie [deg] i polecenie po luzie (backlash).
var deflection: PackedFloat32Array = PackedFloat32Array()
var _cmd_eff: PackedFloat32Array = PackedFloat32Array()
var jammed: bool = false
var jam_deg: float = 0.0
## Klapka trymu tego steru (kanał TAB) i jej wychylenie [deg].
var tab: ControlChannel
var tab_deg: float = 0.0
## Moment zawiasowy [N m] i siła na wolancie [N] (ostatni krok, panel 0).
var hinge_nm: float = 0.0
var stick_force_n: float = 0.0
var floating: bool = false
## Źródło trymu dla klapki (AirframeDamage): -1 = nieustalone.
var trim_source: int = -1
var _phase: float = 0.0
var _rng: RandomNumberGenerator = RandomNumberGenerator.new()


func _init(p_data: ControlChannelData, p_seed: int) -> void:
	d = p_data
	run_pos = ControlCable.new(StringName("%s/run_pos" % p_data.id), p_data.run_pos)
	run_neg = ControlCable.new(StringName("%s/run_neg" % p_data.id), p_data.run_neg)
	_rng.seed = p_seed


func add_panel(index: int, sign: float) -> void:
	panel_indices.append(index)
	signs.append(sign)
	deflection.append(0.0)
	_cmd_eff.append(0.0)


func slack() -> float:
	return run_pos.slack_deg + run_neg.slack_deg


func is_intact() -> bool:
	return not jammed and not run_pos.cut and not run_neg.cut and run_pos.health >= 1.0 and run_neg.health >= 1.0 and slack() <= 0.0


## Krok jednej powierzchni: `cmd_deg` polecenie z kabiny (z trymem jak w
## FDM), `alpha_deg` kąt opływu bez wychylenia, `q` [Pa], `max_deg` ogranicznik.
func step_surface(k_i: int, dt: float, cmd_deg: float, alpha_deg: float, q: float, max_deg: float) -> float:
	var sgn: float = signs[k_i]
	# Luz: polecenie przenosi się dopiero po wybraniu luzu.
	var sl: float = slack()
	var ce: float = clampf(_cmd_eff[k_i], cmd_deg - sl * 0.5, cmd_deg + sl * 0.5) if sl > 0.0 else cmd_deg
	_cmd_eff[k_i] = ce
	var target: float
	var tau: float = TAU_CONNECTED_S
	var qsc: float = q * d.area_m2 * d.chord_m
	var tab_term: float = d.ch_tab * tab_deg
	var free_deg: float = deflection[k_i]
	if qsc > 1.0 and d.ch_delta < 0.0:
		free_deg = -(d.ch_alpha * alpha_deg + tab_term) / d.ch_delta
	floating = false
	if jammed:
		target = jam_deg
	else:
		# Która gałąź musi ciągnąć, żeby z położenia swobodnego dojść do polecenia.
		var need_pos: bool = (ce - free_deg) * sgn > 0.0
		var run: ControlCable = run_pos if need_pos else run_neg
		if run.cut:
			target = free_deg
			tau = TAU_FLOATING_S
			floating = true
		elif run.health >= 1.0:
			target = ce
		else:
			var k: float = K_FRAYED * run.health * d.area_m2 * d.chord_m * 1000.0
			target = (k * ce + qsc * (d.ch_alpha * alpha_deg + tab_term)) / (k - qsc * d.ch_delta)
	var dv: float = deflection[k_i]
	dv += (target - dv) * clampf(dt / tau, 0.0, 1.0)
	if floating and q > 500.0:
		# Swobodny ster drga w strumieniu (namiastka flatteru).
		_phase += dt * TAU * 4.5
		dv += sin(_phase) * clampf(q / 8000.0, 0.0, 1.0) * 0.8 + _rng.randfn(0.0, 0.2)
	dv = clampf(dv, -max_deg, max_deg)
	deflection[k_i] = dv
	if k_i == 0:
		var ch: float = d.ch_alpha * alpha_deg + d.ch_delta * dv + tab_term
		hinge_nm = ch * qsc
		stick_force_n = 0.0 if floating or jammed else hinge_nm * d.force_per_nm
		if run_pos.check_tension(hinge_nm, CABLE_LIMIT_NM) or run_neg.check_tension(hinge_nm, CABLE_LIMIT_NM):
			pass
	return dv


## Klapka trymu (kanał TAB): sprawna = polecenie, przecięta = pływa do zera.
func step_tab(dt: float, cmd_deg: float) -> float:
	var target: float = cmd_deg
	if jammed:
		target = jam_deg
	elif run_pos.cut or run_neg.cut:
		target = 0.0
	tab_deg += (target - tab_deg) * clampf(dt / 0.2, 0.0, 1.0)
	return tab_deg


func cables() -> Array[ControlCable]:
	return [run_pos, run_neg]


## Trafienie w zawias/sektor: zakleszczenie w bieżącym położeniu.
func jam(rng: RandomNumberGenerator) -> void:
	jammed = true
	jam_deg = deflection[0] if not deflection.is_empty() else tab_deg
	jam_deg += rng.randf_range(-2.0, 2.0)
