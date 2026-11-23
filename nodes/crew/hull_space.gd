## Osobna przestrzeń fizyki wnętrza kadłuba.
##
## W tej przestrzeni kadłub stoi w miejscu (układ samolotu = układ świata
## przestrzeni), więc postacie chodzą stabilnie niezależnie od prędkości
## samolotu. Ruch samolotu działa na nie przez grawitację efektywną
## (`CrewMotion.effective_gravity`).
##
## Węzeł jest `top_level`, żeby transformacja rodzica (lecący samolot) nie
## przenosiła się na ciała fizyczne: ich pozycje globalne = pozycje w
## układzie kadłuba. Wszystkie CollisionObject3D pod tym węzłem są
## przenoszone do własnej przestrzeni zaraz po wejściu do drzewa.
class_name HullSpace
extends Node3D

var space: RID


func _init() -> void:
	top_level = true
	space = PhysicsServer3D.space_create()
	PhysicsServer3D.space_set_active(space, true)


func _enter_tree() -> void:
	top_level = true
	transform = Transform3D.IDENTITY
	if not child_entered_tree.is_connected(_on_child_entered):
		child_entered_tree.connect(_on_child_entered)


func _ready() -> void:
	_adopt_recursive(self)


func _notification(what: int) -> void:
	if what == NOTIFICATION_PREDELETE and space.is_valid():
		PhysicsServer3D.free_rid(space)


func _on_child_entered(node: Node) -> void:
	# Dzieci wchodzą do drzewa przed rodzicem-ready; przeniesienie po klatce
	# nie wystarczy (pierwszy krok fizyki byłby w złej przestrzeni), więc
	# przenosimy od razu po ich własnym _ready.
	if not node.is_node_ready():
		node.ready.connect(_adopt_recursive.bind(node), CONNECT_ONE_SHOT)
	else:
		_adopt_recursive(node)


## Przenosi ciało (i jego dzieci) do przestrzeni kadłuba. Wywoływane też
## ręcznie dla ciał dodanych głębiej w hierarchii.
func adopt(body: CollisionObject3D) -> void:
	if body is Area3D:
		PhysicsServer3D.area_set_space(body.get_rid(), space)
	else:
		PhysicsServer3D.body_set_space(body.get_rid(), space)


func _adopt_recursive(node: Node) -> void:
	if node is CollisionObject3D:
		adopt(node as CollisionObject3D)
	for child: Node in node.get_children():
		if not child.child_entered_tree.is_connected(_on_child_entered) and child != self:
			child.child_entered_tree.connect(_on_child_entered)
		_adopt_recursive(child)
