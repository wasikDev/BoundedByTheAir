## Klucz/rój myśliwców atakujących jeden bombowiec. Ustawia myśliwce wokół
## celu (przed nim do ataku czołowego, za nim do ataku od ogona), rozdziela
## rodzaje ataków, usuwa tych, którzy odlecieli daleko, i liczy straty.
##
## Sama grupa to zwykły Node (nie przesuwa się z floating origin); myśliwce
## są dziećmi WorldOrigin, jak cel.
class_name FighterGroup
extends Node

signal fighter_lost(fighter: FighterNode, how: StringName)

## Po przekroczeniu tej odległości od celu wycofany myśliwiec znika [m].
const DESPAWN_M: float = 9000.0

var target: AircraftNode
var fighters: Array[FighterNode] = []
var shot_down: int = 0
var retreated: int = 0
## Kierunek do lotniska myśliwców (ucieczka uszkodzonych), w świecie.
var home_dir: Vector3 = Vector3(1.0, 0.0, 0.0)
var _next_seed: int = 1


## Grupa pod WorldOrigin celu.
static func create(p_target: AircraftNode, seed: int = 1) -> FighterGroup:
	var g: FighterGroup = FighterGroup.new()
	g.name = "FighterGroup_%d" % seed
	g.target = p_target
	g._next_seed = seed * 100 + 1
	p_target.get_parent().add_child(g)
	CombatHits.of(g).register_bomber(p_target)
	return g


## Nowy atak `count` myśliwców; połowa od czoła, reszta od ogona i z boku.
## `data` = wszystkie tego typu (null: mieszany rój, co drugi Fw 190).
func launch(count: int, data: FighterData = null) -> Array[FighterNode]:
	var out: Array[FighterNode] = []
	var tv: Vector3 = target.fm.state.velocity
	var fwd: Vector3 = Vector3(tv.x, 0.0, tv.z)
	fwd = fwd.normalized() if fwd.length() > 1.0 else Vector3.FORWARD
	var right: Vector3 = fwd.cross(Vector3.UP).normalized()
	for i: int in count:
		var kind: FighterPilot.Attack = FighterPilot.Attack.HEAD_ON
		if i % 4 == 1:
			kind = FighterPilot.Attack.TAIL
		elif i % 4 == 3:
			kind = FighterPilot.Attack.BEAM
		var side: float = -1.0 if i % 2 == 0 else 1.0
		var pos: Vector3
		var vel: Vector3
		match kind:
			FighterPilot.Attack.HEAD_ON:
				# Rój przed bombowcem, na kursie przeciwnym, wyżej (nadlatuje z przodu).
				pos = target.position + fwd * (4200.0 + 150.0 * i) + right * side * (300.0 + 60.0 * i) + Vector3.UP * 500.0
				vel = -fwd * 150.0
			FighterPilot.Attack.TAIL:
				pos = target.position - fwd * 2600.0 + right * side * 400.0 + Vector3.UP * 450.0
				vel = fwd * 150.0
			_:
				pos = target.position + fwd * 900.0 + right * side * 2200.0 + Vector3.UP * 500.0
				vel = -right * side * 150.0
		# Mieszany rój: co drugi to Fw 190 A-6 (ten sam pilot AI i uszkodzenia).
		var fd: FighterData = data
		if fd == null:
			fd = FighterData.fw190a6() if i % 2 == 1 else FighterData.bf109g6()
		var f: FighterNode = FighterNode.spawn(target.get_parent() as Node3D, target, pos, vel, _next_seed, fd)
		_next_seed += 1
		f.pilot.side = side
		f.pilot.home_dir = home_dir
		f.pilot.choose_attack(kind)
		if kind == FighterPilot.Attack.HEAD_ON:
			# Nadlatuje już z przodu: od razu podejście (punkt jest za nim).
			f.pilot.state = FighterPilot.State.ATTACK
		f.destroyed.connect(_on_destroyed)
		f.tree_exiting.connect(func() -> void: fighters.erase(f))
		fighters.append(f)
		out.append(f)
	return out


func _on_destroyed(f: FighterNode, how: StringName) -> void:
	fighters.erase(f)
	shot_down += 1
	fighter_lost.emit(f, how)


func _physics_process(_dt: float) -> void:
	if target == null or not is_instance_valid(target):
		return
	for f: FighterNode in fighters.duplicate():
		if not is_instance_valid(f):
			fighters.erase(f)
			continue
		if f.out_of_fight and f.position.distance_to(target.position) > DESPAWN_M:
			fighters.erase(f)
			retreated += 1
			CombatHits.of(self).unregister(f)
			f.queue_free()


func alive() -> int:
	return fighters.size()
