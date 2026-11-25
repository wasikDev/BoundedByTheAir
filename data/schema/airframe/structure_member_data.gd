## Element nośny (docs/AIRFRAME.md §5.1): dźwigar, podłużnica, dźwigar
## usterzenia — odcinek z przekrojem i nośnością na zginanie w przekroju
## `station` (moment od sił paneli `outboard_panels` na zewnątrz).
class_name StructureMemberData
extends Resource

enum Kind { SPAR_FRONT, SPAR_REAR, LONGERON, STAB_SPAR, FIN_SPAR }

@export var id: StringName = &""
@export var kind: Kind = Kind.SPAR_FRONT
## Grupa przekroju (dźwigary jednej grupy dzielą obciążenie, np. "wing_L2").
@export var section: StringName = &""
@export var from: Vector3 = Vector3.ZERO
@export var to: Vector3 = Vector3.ZERO
@export var radius_m: float = 0.12
## Udział w nośności przekroju (przedni dźwigar więcej).
@export var share: float = 0.5
## Punkt przekroju i oś zginania (moment = Σ r × F paneli · oś).
@export var station: Vector3 = Vector3.ZERO
@export var bending_axis: Vector3 = Vector3.FORWARD
## Moment dopuszczalny przekroju (wszystkie elementy sprawne) [N m].
@export var allowable_nm: float = 1.0e6
## Panele (SurfaceData.name), które odpadają, gdy przekrój pęknie.
@export var outboard_panels: PackedStringArray = PackedStringArray()
## Energia trafień, która niszczy element [J] (kratownica dźwigara B-17).
@export var toughness_j: float = 60000.0
