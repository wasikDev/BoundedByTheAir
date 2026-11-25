## Kanał sterowania (docs/AIRFRAME.md §5.2): pętla linek od wolantu/pedałów
## lub koła trymu do powierzchni, momenty zawiasowe i klapka trymu.
class_name ControlChannelData
extends Resource

enum Kind { AILERON, ELEVATOR, RUDDER, TAB }

@export var id: StringName = &""
@export var kind: Kind = Kind.ELEVATOR
## Panele (SurfaceData.name) poruszane tym kanałem.
@export var surfaces: PackedStringArray = PackedStringArray()
## Trasy obu gałęzi pętli linek (układ samolotu): „ciągnie +” i „ciągnie −”.
@export var run_pos: PackedVector3Array = PackedVector3Array()
@export var run_neg: PackedVector3Array = PackedVector3Array()
## Klapka trymu tego steru (id kanału TAB) i jej skuteczność.
@export var tab: StringName = &""
## Współczynniki momentu zawiasowego [1/deg] (HIST-TODO: szacunki z teorii
## cienkiego profilu dla steru ~30% cięciwy z wyważeniem).
@export var ch_alpha: float = -0.003
@export var ch_delta: float = -0.006
@export var ch_tab: float = -0.004
## Cięciwa i powierzchnia steru (część panelu) [m], [m²].
@export var chord_m: float = 0.8
@export var area_m2: float = 3.0
## Wychylenie klapki przy pełnym trymie [deg] (TAB).
@export var tab_max_deg: float = 15.0
## Zawiasy (trafienie w zawias/sektor = zakleszczenie).
@export var hinge_points: PackedVector3Array = PackedVector3Array()
## Przełożenie: moment na zawiasie [N m] -> siła na wolancie [N].
@export var force_per_nm: float = 0.02
