## Jedna sieć płynowa (paliwo jednej strony, olej silnika, hydraulika...).
class_name FluidNetworkData
extends SimData

enum Fluid { FUEL, OIL, HYDRAULIC, OXYGEN, AIR, ALCOHOL }

@export var id: StringName = &""
@export var fluid: Fluid = Fluid.FUEL
## Gęstość [kg/L]; gaz: w warunkach normalnych (O2 0,001429, powietrze 0,001225).
@export var density_kg_l: float = 0.72
## Prężność par w 38 °C [kPa] (benzyna 100/130: ok. 48 kPa = 7 psi RVP).
## Ciecz w przewodzie nie zejdzie poniżej prężności par (kawitacja, korek
## parowy); 0 = brak (olej, płyn hydrauliczny: granica = próżnia).
@export var vapor_kpa_38c: float = 0.0
## Lepkość zależna od temperatury (olej): przewodność przewodów, zaworów
## i reduktorów mnoży się przez exp(viscosity_k * (T - viscosity_ref_c)),
## T = temperatura węzła źródłowego. Zimny olej płynie słabo (wysokie
## ciśnienie przed łożyskami, ociężały regulator turbo). 0 = bez zmian.
@export var viscosity_k: float = 0.0
@export var viscosity_ref_c: float = 80.0
## Częstotliwość kroku [Hz] (dzielnik 120).
@export var rate_hz: int = 120
@export var nodes: Array[FluidNodeData] = []
@export var links: Array[FluidLinkData] = []


func is_gas() -> bool:
	return fluid == Fluid.OXYGEN or fluid == Fluid.AIR


func validate() -> PackedStringArray:
	var errors: PackedStringArray = super.validate()
	var label: String = "%s/%s" % [_label(), id]
	if id == &"":
		errors.append("%s: brak 'id' sieci" % label)
	if 120 % maxi(rate_hz, 1) != 0:
		errors.append("%s: rate_hz musi dzielić 120" % label)
	var ids: Dictionary = {}
	for n: FluidNodeData in nodes:
		if n == null or n.id == &"":
			errors.append("%s: węzeł bez id" % label)
			continue
		if ids.has(n.id):
			errors.append("%s: powtórzone id %s" % [label, n.id])
		ids[n.id] = true
		_require_positive(errors, "%s/%s" % [label, n.id], "volume_l", n.volume_l)
		if n.kind == FluidNodeData.Kind.TANK:
			_require_positive(errors, "%s/%s" % [label, n.id], "height_m", n.height_m)
	for l: FluidLinkData in links:
		if l == null or l.id == &"":
			errors.append("%s: połączenie bez id" % label)
			continue
		if ids.has(l.id):
			errors.append("%s: powtórzone id %s" % [label, l.id])
		ids[l.id] = true
		if not _has_node(l.from) or (l.to != &"ambient" and not _has_node(l.to)):
			errors.append("%s/%s: nieznany węzeł from/to" % [label, l.id])
		if l.kind == FluidLinkData.Kind.PUMP and l.drive_full <= 0.0:
			errors.append("%s/%s: drive_full musi być > 0" % [label, l.id])
	return errors


func _has_node(node_id: StringName) -> bool:
	for n: FluidNodeData in nodes:
		if n != null and n.id == node_id:
			return true
	return false
