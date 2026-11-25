## Panel poszycia (docs/AIRFRAME.md §4): prostokąt w układzie samolotu,
## materiał, panel aerodynamiczny pod spodem i strefa wnętrza.
class_name SkinPanelData
extends Resource

enum Mat { DURAL, FABRIC, GLASS, PLEXI, ARMOR }

@export var id: StringName = &""
@export var center: Vector3 = Vector3.ZERO
## Normalna na zewnątrz i oś „u” prostokąta (druga oś = normal × u).
@export var normal: Vector3 = Vector3.UP
@export var u_axis: Vector3 = Vector3.RIGHT
@export var size: Vector2 = Vector2.ONE
@export var material: Mat = Mat.DURAL
@export var thickness_mm: float = 1.0
## SurfaceData.name panelu aerodynamicznego (puste = kadłub/opór kadłuba).
@export var aero_panel: StringName = &""
## Górna (podciśnienie) czy dolna powierzchnia profilu.
@export var upper: bool = true
## Panel przy krawędzi natarcia (zerwanie psuje przeciągnięcie).
@export var leading_edge: bool = false
## Strefa wnętrza za panelem (przeciąg, zimno, ciąg kominowy).
@export var zone: StringName = &""
## Siła rozrywająca brzegi dziury [N]: q · A_dziur > tear_n -> dziura rośnie.
@export var tear_n: float = 6000.0


func area_m2() -> float:
	return size.x * size.y


func basis() -> Basis:
	var n: Vector3 = normal.normalized()
	var u: Vector3 = (u_axis - n * u_axis.dot(n)).normalized()
	return Basis(u, n.cross(u), n)
