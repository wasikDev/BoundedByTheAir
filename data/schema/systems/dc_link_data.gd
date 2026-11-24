## Połączenie dwóch szyn: przewód z opcjonalnym przełącznikiem/stycznikiem
## i zabezpieczeniem.
class_name DcLinkData
extends Resource

@export var id: StringName = &""
@export var from: StringName = &""
@export var to: StringName = &""
@export var position: Vector3 = Vector3.ZERO
@export var zone: StringName = &""
@export var r_ohm: float = 0.002
@export var control: StringName = &""
@export var protection: DcProtectionData
