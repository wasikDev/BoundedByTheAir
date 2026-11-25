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
## Ramki grup przyrządów na tablicy: (x, y, szerokość, wysokość) i kolor.
@export var frames: PackedVector4Array = PackedVector4Array()
@export var frame_colors: PackedColorArray = PackedColorArray()
## Opcjonalny model kokpitu (glTF) z ruchomymi częściami (CockpitModel);
## pusty = kokpit proceduralny (CockpitCabin).
@export var model_path: String = ""


func validate() -> PackedStringArray:
	var errors: PackedStringArray = super.validate()
	for i: InstrumentData in instruments:
		errors.append_array(i.validate())
	var probe: ControlInputs = ControlInputs.new()
	probe.ensure_engines(4)
	for c: CockpitControlData in controls:
		errors.append_array(c.validate())
		if is_nan(probe.get_value(c.binding)) and not c.binding.contains("/"):
			errors.append("%s/%s: nieznane binding '%s'" % [_label(), c.name, c.binding])
	return errors


## Wiązania, których nie zna ControlInputs, czyli przełączniki instalacji
## (`elec/gen_1`, `fuel/booster_2`...). Sprawdza je AircraftData z SystemsData.
func system_bindings() -> PackedStringArray:
	var out: PackedStringArray = []
	var probe: ControlInputs = ControlInputs.new()
	probe.ensure_engines(4)
	for c: CockpitControlData in controls:
		if is_nan(probe.get_value(c.binding)):
			out.append(c.binding)
	return out
