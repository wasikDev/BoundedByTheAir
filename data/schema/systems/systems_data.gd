## Wszystkie instalacje jednego samolotu: sieci płynowe, sieci DC i
## czujniki. Topologię generuje `tools/gen_systems_data.py`.
class_name SystemsData
extends SimData

@export var fluid_networks: Array[FluidNetworkData] = []
@export var dc_networks: Array[DcNetworkData] = []
@export var sensors: Array[SensorData] = []
## Początkowe położenia przełączników: id -> wartość.
@export var control_defaults: Dictionary = {}
## Role elementów, z których korzysta reszta symulacji (kod nie zna nazw
## z danych): rola -> "sieć/element". Role: "starter/<silnik>",
## "feather_pump/<silnik>", "gear_motor", "flap_motor".
@export var roles: Dictionary = {}
## Procedury załogi (checklisty, S8): nazwa -> lista kroków (słowniki
## "do", "t", ...; opis w tools/gen_systems_data.py procedures()).
@export var procedures: Dictionary = {}


func validate() -> PackedStringArray:
	var errors: PackedStringArray = super.validate()
	var elements: Dictionary = {}
	var net_ids: Dictionary = {}
	for f: FluidNetworkData in fluid_networks:
		if f == null:
			errors.append("%s: pusta sieć płynowa" % _label())
			continue
		if net_ids.has(f.id):
			errors.append("%s: powtórzona sieć %s" % [_label(), f.id])
		net_ids[f.id] = true
		errors.append_array(f.validate())
		for n: FluidNodeData in f.nodes:
			elements[StringName("%s/%s" % [f.id, n.id])] = true
		for l: FluidLinkData in f.links:
			elements[StringName("%s/%s" % [f.id, l.id])] = true
	for d: DcNetworkData in dc_networks:
		if d == null:
			errors.append("%s: pusta sieć DC" % _label())
			continue
		if net_ids.has(d.id):
			errors.append("%s: powtórzona sieć %s" % [_label(), d.id])
		net_ids[d.id] = true
		errors.append_array(d.validate())
		for b: DcBusData in d.buses:
			elements[StringName("%s/%s" % [d.id, b.id])] = true
		for s: DcSourceData in d.sources:
			elements[StringName("%s/%s" % [d.id, s.id])] = true
		for l: DcLoadData in d.loads:
			elements[StringName("%s/%s" % [d.id, l.id])] = true
		for k: DcLinkData in d.links:
			elements[StringName("%s/%s" % [d.id, k.id])] = true
	for r: Variant in roles:
		if not elements.has(StringName(str(roles[r]))):
			errors.append("%s: rola %s wskazuje nieznany element %s" % [_label(), r, roles[r]])
	for s: SensorData in sensors:
		if s == null or s.key == &"":
			errors.append("%s: czujnik bez klucza" % _label())
			continue
		if not elements.has(s.element):
			errors.append("%s: czujnik %s wskazuje nieznany element %s" % [_label(), s.key, s.element])
		for alt: String in s.alternatives:
			if not elements.has(StringName(alt)):
				errors.append("%s: czujnik %s: nieznany element %s" % [_label(), s.key, alt])
		if s.power_bus != &"" and not elements.has(s.power_bus):
			errors.append("%s: czujnik %s: nieznana szyna zasilania %s" % [_label(), s.key, s.power_bus])
	return errors


## Wszystkie identyfikatory przełączników, których używa instalacja
## (domyślne położenia i pola `control` elementów).
func control_ids() -> Dictionary:
	var out: Dictionary = {}
	for k: Variant in control_defaults:
		out[StringName(str(k))] = true
	for f: FluidNetworkData in fluid_networks:
		if f == null:
			continue
		for l: FluidLinkData in f.links:
			if l.control != &"":
				out[l.control] = true
			if l.set_control != &"":
				out[l.set_control] = true
	for d: DcNetworkData in dc_networks:
		if d == null:
			continue
		for s: DcSourceData in d.sources:
			if s.control != &"":
				out[s.control] = true
		for l: DcLoadData in d.loads:
			if l.control != &"":
				out[l.control] = true
		for k: DcLinkData in d.links:
			if k.control != &"":
				out[k.control] = true
	for s: SensorData in sensors:
		if s != null and s.select_control != &"":
			out[s.select_control] = true
	return out
