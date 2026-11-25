## Sieć płynowa o parametrach skupionych: węzły (objętości z ciśnieniem)
## i połączenia (przewody, zawory, pompy). Krok niejawny względem ciśnień:
## przepływy zlinearyzowane wokół bieżącego stanu, układ
##   (1/s_i + dt·Σg) Δp_i − dt·Σ g Δp_j = −dt·ΣQ0
## rozwiązany gęsto (kilkanaście węzłów), potem przepływy przeniesione
## zachowawczo: płyn znika tylko przez wycieki, przelew i pobór odbiorników.
class_name FluidNetwork
extends RefCounted

const AMBIENT: StringName = &"ambient"

var data: FluidNetworkData
var id: StringName
var rho: float
var nodes: Array[FluidNode] = []
var links: Array[FluidLink] = []
## Pobór zewnętrzny [L/s] na węzeł (np. gaźnik); ujemny = dopływ.
var demand: PackedFloat64Array = PackedFloat64Array()
## Ile poboru faktycznie dostarczono w ostatnim kroku [L/s].
var delivered: PackedFloat64Array = PackedFloat64Array()
## Bilans od startu [L]: upływ do otoczenia (wycieki, przelew, odpowietrzenie)
## i pobór odbiorników.
var lost_l: float = 0.0
var consumed_l: float = 0.0
## Zdarzenia wycieków dla efektów i dźwięku (docs/SYSTEMS.md §11.3), zbierane
## i opróżniane przez AircraftSystems: {type: &"leak_started"/&"leak_changed"/
## &"leak_stopped", element: "sieć/węzeł", fluid, rate_l_s, position, zone}.
var events: Array[Dictionary] = []

const LEAK_START_L_S: float = 0.002
const LEAK_STOP_L_S: float = 0.0008
const FLUID_NAMES: Array[StringName] = [&"fuel", &"oil", &"hydraulic", &"oxygen", &"", &"alcohol"]
var _leak_reported: PackedFloat64Array = PackedFloat64Array()

var _index: Dictionary = {}
var _accum: float = 0.0
## Przesunięcie temperatury do lepkości [°C] (np. olej rozcieńczony
## paliwem jest rzadszy, jakby był cieplejszy). Ustawia sprzężenie z silnikiem.
var viscosity_shift_c: float = 0.0
# Gałęzie bieżącego kroku (połączenia, wycieki, pobory).
var _br_a: PackedInt32Array = PackedInt32Array()
var _br_b: PackedInt32Array = PackedInt32Array()
var _br_q0: PackedFloat64Array = PackedFloat64Array()
var _br_g: PackedFloat64Array = PackedFloat64Array()
## −∂Q/∂p_b (różne od _br_g tylko dla reduktorów, których otwarcie zależy
## od ciśnienia za nimi).
var _br_gb: PackedFloat64Array = PackedFloat64Array()
## >= 0: indeks połączenia; -1: wyciek węzła; -2: pobór węzła.
var _br_kind: PackedInt32Array = PackedInt32Array()
var _br_one_way: PackedByteArray = PackedByteArray()


func _init(p_data: FluidNetworkData) -> void:
	data = p_data
	id = p_data.id
	rho = p_data.density_kg_l
	for nd: FluidNodeData in p_data.nodes:
		_index[nd.id] = nodes.size()
		nodes.append(FluidNode.new(nd))
	for ld: FluidLinkData in p_data.links:
		var l: FluidLink = FluidLink.new(ld)
		l.from_i = int(_index[ld.from])
		l.to_i = -1 if ld.to == AMBIENT else int(_index[ld.to])
		_index[ld.id] = -1 - links.size()  # połączenia: ujemne indeksy
		if l.to_i >= 0:
			l.dz = nodes[l.to_i].position - nodes[l.from_i].position
		links.append(l)
	demand.resize(nodes.size())
	delivered.resize(nodes.size())
	_leak_reported.resize(nodes.size())


## Mnożnik przewodności od lepkości w temperaturze t_c (1 = jak w danych).
func viscosity_factor(t_c: float) -> float:
	if data.viscosity_k == 0.0:
		return 1.0
	return clampf(exp(data.viscosity_k * (t_c + viscosity_shift_c - data.viscosity_ref_c)), 0.01, 4.0)


func fluid_name() -> StringName:
	return FLUID_NAMES[data.fluid]


func node(node_id: StringName) -> FluidNode:
	var i: int = int(_index.get(node_id, -1))
	return nodes[i] if i >= 0 and _index.has(node_id) else null


func link(link_id: StringName) -> FluidLink:
	if not _index.has(link_id):
		return null
	var i: int = int(_index[link_id])
	return links[-1 - i] if i < 0 else null


func element(el_id: StringName) -> SystemElement:
	var n: FluidNode = node(el_id)
	if n != null:
		return n
	return link(el_id)


func set_demand(node_id: StringName, l_s: float) -> void:
	demand[int(_index[node_id])] = l_s


func get_delivered(node_id: StringName) -> float:
	return delivered[int(_index[node_id])]


## Ile płynu jest w sieci [L].
func total_fluid() -> float:
	var s: float = 0.0
	for n: FluidNode in nodes:
		s += n.fluid_l
	return s


## Czy najbliższe tick(dt) wykona krok sieci (żeby sprzężenia mogły
## przygotować dane tylko wtedy, gdy będą użyte).
func will_step(dt: float) -> bool:
	return _accum + dt + 1e-9 >= 1.0 / float(data.rate_hz)


## Krok o częstotliwości sieci (wołany co krok 120 Hz).
func tick(dt: float, env: SystemEnv, controls: SystemControls) -> void:
	_accum += dt
	var step_dt: float = 1.0 / float(data.rate_hz)
	if _accum + 1e-9 >= step_dt:
		_accum -= step_dt
		step(step_dt, env, controls)


func step(dt: float, env: SystemEnv, controls: SystemControls) -> void:
	var g: Vector3 = env.g_eff
	var n: int = nodes.size()
	for nd: FluidNode in nodes:
		nd.step_thermal(dt, env.ambient_c)
		nd.step_sealing(dt)
		nd.update_pressure(rho, g, env.ambient_kpa, data.vapor_kpa_38c)
		if data.viscosity_k != 0.0:
			nd.visc = viscosity_factor(nd.temperature_c)
	_br_a.clear()
	_br_b.clear()
	_br_q0.clear()
	_br_g.clear()
	_br_gb.clear()
	_br_kind.clear()
	_br_one_way.clear()
	# Połączenia.
	for li: int in links.size():
		var l: FluidLink = links[li]
		var p_to: float = nodes[l.to_i].pressure_kpa if l.to_i >= 0 else 0.0
		l.update_state(dt, env, controls, p_to)
		var a: FluidNode = nodes[l.from_i]
		var dp: float = a.pressure_kpa - p_to
		if l.to_i >= 0:
			dp += rho * g.dot(l.dz)
		var qg: Vector2 = l.flow_law(dp)
		if qg.y == 0.0 and qg.x == 0.0:
			continue  # zamknięty zawór, stojąca pompa bez obejścia: brak gałęzi
		var is_pump: bool = l.kind == FluidLinkData.Kind.PUMP
		if a.visc != 1.0 and not is_pump:
			qg *= a.visc
		# Rura ssąca nad dnem zbiornika: poniżej niej nic nie wypływa.
		if l.min_fill > 0.0 and qg.x > 0.0:
			qg *= clampf((a.fluid_l / a.d.volume_l - l.min_fill) / 0.01, 0.0, 1.0)
		# Pompa zasysająca parę (kawitacja, korek parowy): wydatek maleje
		# z udziałem cieczy w przewodzie ssawnym.
		if is_pump and a.is_line:
			qg *= clampf((a.fluid_l / a.d.volume_l - 0.6) / 0.4, 0.0, 1.0)
		# Odsłonięty wylot zbiornika ogranicza wypływ z niego.
		if qg.x > 0.0 or l.one_way:
			qg *= a.port
		elif qg.x < 0.0 and l.to_i >= 0:
			qg *= nodes[l.to_i].port
		_br_a.append(l.from_i)
		_br_b.append(l.to_i)
		_br_q0.append(qg.x)
		_br_g.append(qg.y)
		_br_gb.append(qg.y)
		_br_kind.append(li)
		_br_one_way.append(1 if l.one_way else 0)
		if l.kind == FluidLinkData.Kind.REGULATOR:
			_br_gb[_br_gb.size() - 1] += l.regulator_sensitivity(dp) * (a.port if qg.x > 0.0 else 1.0)
	# Wycieki węzłów do otoczenia.
	for ni: int in n:
		var nd: FluidNode = nodes[ni]
		nd.leak_l_s = 0.0
		var f: SystemFault = nd.faults.get(SystemFault.Kind.LEAK) as SystemFault
		if f == null or f.value <= 0.0:
			continue
		var p_leak: float = nd.leak_pressure(rho, g)
		var gas: bool = data.is_gas()
		# Ciecz wycieka tylko pod nadciśnieniem; do przewodu gazu pod
		# podciśnieniem (ssanie żyroskopów) dziurą wpada powietrze.
		if p_leak <= 0.0 and not gas:
			continue
		var gl: float
		if gas:
			var rho_node: float = rho * (maxf(p_leak, 0.0) + env.ambient_kpa) / SystemEnv.P_STD_KPA
			gl = 0.62 * f.value * 1e-3 * sqrt(2.0 * rho_node) / rho
		else:
			gl = FluidLink.orifice_conductance(f.value, rho)
		var qg: Vector2 = FluidLink.sqrt_law(gl, p_leak)
		_add_branch(ni, -1, qg, -1, not gas)
	# Pobory (stały przepływ, bez zależności od ciśnienia).
	for ni: int in n:
		if demand[ni] != 0.0:
			_add_branch(ni, -1, Vector2(demand[ni], 0.0), -2, false)
	# Układ równań na przyrosty ciśnień; połączenia jednokierunkowe metodą
	# zbioru aktywnego (otwórz/zamknij i rozwiąż ponownie, najwyżej 4 razy).
	var nb: int = _br_a.size()
	var active: PackedByteArray = PackedByteArray()
	active.resize(nb)
	for k: int in nb:
		active[k] = 1 if _br_one_way[k] == 0 or _br_q0[k] > 0.0 else 0
	var dp_v: PackedFloat64Array = _solve(dt, n, active)
	for iter: int in 4:
		var changed: bool = false
		for k: int in nb:
			if _br_one_way[k] == 0 or _br_g[k] <= 0.0 and _br_q0[k] <= 0.0:
				continue
			var ib0: int = _br_b[k]
			var q_pred: float = _br_q0[k] + _br_g[k] * dp_v[_br_a[k]] - _br_gb[k] * (dp_v[ib0] if ib0 >= 0 else 0.0)
			if active[k] == 1 and q_pred < 0.0:
				active[k] = 0
				changed = true
			elif active[k] == 0 and q_pred > 0.0:
				active[k] = 1
				changed = true
		if not changed:
			break
		dp_v = _solve(dt, n, active)
	# Przepływy końcowe i ograniczenie do dostępnego płynu.
	var q: PackedFloat64Array = PackedFloat64Array()
	q.resize(_br_a.size())
	var out_v: PackedFloat64Array = PackedFloat64Array()
	out_v.resize(n)
	var in_v: PackedFloat64Array = PackedFloat64Array()
	in_v.resize(n)
	for k: int in _br_a.size():
		var ib: int = _br_b[k]
		var qk: float = 0.0
		if active[k] == 1:
			qk = _br_q0[k] + _br_g[k] * dp_v[_br_a[k]] - _br_gb[k] * (dp_v[ib] if ib >= 0 else 0.0)
		if _br_one_way[k] == 1 and qk < 0.0:
			qk = 0.0
		q[k] = qk
		if qk > 0.0:
			out_v[_br_a[k]] += qk
			if ib >= 0:
				in_v[ib] += qk
		elif ib >= 0:
			out_v[ib] -= qk
			in_v[_br_a[k]] -= qk
	var scale: PackedFloat64Array = PackedFloat64Array()
	scale.resize(n)
	for i: int in n:
		var avail: float = nodes[i].fluid_l + in_v[i] * dt
		scale[i] = 1.0 if out_v[i] * dt <= avail or out_v[i] <= 0.0 else maxf(avail, 0.0) / (out_v[i] * dt)
	for i: int in n:
		delivered[i] = 0.0
	for l: FluidLink in links:
		l.flow_l_s = 0.0
	for k: int in _br_a.size():
		var qk: float = q[k]
		var src: int = _br_a[k] if qk >= 0.0 else _br_b[k]
		var dst: int = _br_b[k] if qk >= 0.0 else _br_a[k]
		var amount: float = absf(qk) * dt
		if src >= 0:
			amount = minf(amount * scale[src], nodes[src].fluid_l)
			nodes[src].fluid_l -= amount
		else:
			lost_l -= amount  # dopływ z otoczenia (np. powietrze do podciśnienia)
		if dst >= 0:
			nodes[dst].fluid_l += amount
		var signed: float = amount / dt * (1.0 if qk >= 0.0 else -1.0)
		var kind: int = _br_kind[k]
		if kind >= 0:
			links[kind].flow_l_s = signed
			if dst < 0:
				lost_l += amount
		elif kind == -1:
			nodes[_br_a[k]].leak_l_s = signed
			if dst < 0:
				lost_l += amount
		else:
			# Pobór: liczony jako zużycie, nie upływ (cofnij korektę otoczenia).
			if dst < 0:
				consumed_l += amount
			else:
				consumed_l -= amount
				lost_l += amount
			delivered[_br_a[k]] = signed
	for l: FluidLink in links:
		l.running_dry = l.d.kind == FluidLinkData.Kind.PUMP and l.speed > 0.1 and nodes[l.from_i].fluid_l <= 1e-6
	_report_leaks()
	# Przelew zbiorników ponad pojemność (odpowietrzenie).
	# Ciśnienia po kroku liczy dopiero następny krok (z tych samych ilości
	# płynu); czujniki widzą stan sprzed ostatniego przepływu (1 krok sieci).
	for nd: FluidNode in nodes:
		if nd.is_line:
			continue
		# Pełny zbiornik jest sztywny (zawór pływakowy); przelew odpowietrzeniem
		# dopiero przy nadciśnieniu ok. 40 kPa (0,2% ponad pojemność).
		var vmax: float = nd.d.volume_l * 1.002
		if nd.d.kind == FluidNodeData.Kind.TANK and nd.fluid_l > vmax:
			lost_l += nd.fluid_l - vmax
			nd.fluid_l = vmax


func _report_leaks() -> void:
	var fname: StringName = fluid_name()
	if fname == &"":
		return
	for i: int in nodes.size():
		var nd: FluidNode = nodes[i]
		var rate: float = nd.leak_l_s
		var rep: float = _leak_reported[i]
		var kind: StringName = &""
		if rep <= 0.0 and rate >= LEAK_START_L_S:
			kind = &"leak_started"
		elif rep > 0.0 and rate < LEAK_STOP_L_S:
			kind = &"leak_stopped"
			rate = 0.0
		elif rep > 0.0 and absf(rate - rep) > 0.25 * rep:
			kind = &"leak_changed"
		if kind == &"":
			continue
		_leak_reported[i] = rate
		events.append({"type": kind, "element": StringName("%s/%s" % [id, nd.id]), "fluid": fname,
			"rate_l_s": rate, "position": nd.position, "zone": nd.zone})


func _solve(dt: float, n: int, active: PackedByteArray) -> PackedFloat64Array:
	var a_m: PackedFloat64Array = PackedFloat64Array()
	a_m.resize(n * n)
	var rhs: PackedFloat64Array = PackedFloat64Array()
	rhs.resize(n)
	for i: int in n:
		a_m[i * n + i] = 1.0 / nodes[i].stiffness
	for k: int in _br_a.size():
		if active[k] == 0:
			continue
		var ia: int = _br_a[k]
		var ib: int = _br_b[k]
		var ga: float = _br_g[k] * dt
		var gb: float = _br_gb[k] * dt
		var q0: float = _br_q0[k] * dt
		a_m[ia * n + ia] += ga
		rhs[ia] -= q0
		if ib >= 0:
			a_m[ia * n + ib] -= gb
			a_m[ib * n + ia] -= ga
			a_m[ib * n + ib] += gb
			rhs[ib] += q0
	return DenseSolver.solve(a_m, rhs, n)


func _add_branch(a: int, b: int, qg: Vector2, kind: int, one_way: bool) -> void:
	_br_a.append(a)
	_br_b.append(b)
	_br_q0.append(qg.x)
	_br_g.append(qg.y)
	_br_gb.append(qg.y)
	_br_kind.append(kind)
	_br_one_way.append(1 if one_way else 0)
