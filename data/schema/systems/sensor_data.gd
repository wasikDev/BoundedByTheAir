## Czujnik/wskaźnik wpięty w element instalacji. Wynik trafia do
## `AircraftSystems.values[key]` (te same klucze czytają przyrządy).
class_name SensorData
extends Resource

enum Quantity { PRESSURE_KPA, FLUID_L, FILL, FLOW_L_S, VOLTAGE, CURRENT, SPEED, POSITION, OK }

@export var key: StringName = &""
## Sieć i element: "sieć/element".
@export var element: StringName = &""
@export var quantity: Quantity = Quantity.PRESSURE_KPA
## Wskazanie = surowa wartość × scale + offset (np. kPa -> psi: 0.145038).
@export var scale: float = 1.0
@export var offset: float = 0.0
## Bezwładność wskazówki [s].
@export var tau_s: float = 0.3
## Wskaźnik z przełącznikiem (np. ilość paliwa: wybór zbiornika):
## elementy do wyboru i sterowanie (wartość = indeks, zaokrąglana).
## Puste = tylko `element`.
@export var alternatives: PackedStringArray = PackedStringArray()
@export var select_control: StringName = &""
## Zasilanie wskaźnika elektrycznego: "sieć/szyna" (pusty = mechaniczny).
@export var power_bus: StringName = &""
@export var min_power_v: float = 18.0
## Co pokazuje bez zasilania (wskazówka opada).
@export var unpowered_value: float = 0.0
