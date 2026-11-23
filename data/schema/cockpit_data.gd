## Kokpit: tablica przyrządów i elementy sterujące (układ samolotu).
class_name CockpitData
extends SimData

@export var instruments: Array[InstrumentData] = []
@export var controls: Array[CockpitControlData] = []
## Tablica przyrządów i pulpit przepustnic (bryły grafiki): środek, rozmiar.
@export var panel_center: Vector3 = Vector3.ZERO
@export var panel_size: Vector3 = Vector3.ONE
@export var pedestal_center: Vector3 = Vector3.ZERO
@export var pedestal_size: Vector3 = Vector3.ONE


func validate() -> PackedStringArray:
	var errors: PackedStringArray = super.validate()
	for i: InstrumentData in instruments:
		errors.append_array(i.validate())
	var probe: ControlInputs = ControlInputs.new()
	probe.ensure_engines(4)
	for c: CockpitControlData in controls:
		errors.append_array(c.validate())
		if is_nan(probe.get_value(c.binding)):
			errors.append("%s/%s: nieznane binding '%s'" % [_label(), c.name, c.binding])
	return errors
