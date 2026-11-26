## Ziemia z mapy misji: ląd, morze, rzeki, lasy, miasta i lotniska z
## MissionTerrain/MissionData malowane raz do tekstury (SubViewport ->
## ImageTexture z mipmapami) i podawane shaderowi ziemi (ground.gdshader).
## Dzięki temu z samolotu widać to samo wybrzeże i miasta, co na mapie
## nawigatora (nawigacja z widoku ziemi, dryfomierz).
class_name MissionGround
extends Node

const TEX_W: int = 4096

var mission: MissionData
var material: ShaderMaterial
var texture: ImageTexture
var _vp: SubViewport


## Maluje teren misji i podpina go do materiału ziemi (asynchronicznie:
## tekstura jest gotowa po jednej klatce renderowania).
static func attach(parent: Node, p_mission: MissionData, p_material: ShaderMaterial) -> MissionGround:
	var g: MissionGround = MissionGround.new()
	g.name = "MissionGround"
	g.mission = p_mission
	g.material = p_material
	parent.add_child(g)
	return g


func _ready() -> void:
	var span: Vector2 = mission.map_max - mission.map_min
	_vp = SubViewport.new()
	_vp.size = Vector2i(TEX_W, int(TEX_W * span.y / span.x))
	_vp.disable_3d = true
	_vp.render_target_update_mode = SubViewport.UPDATE_ONCE
	add_child(_vp)
	var c: GroundCanvas = GroundCanvas.new()
	c.mission = mission
	c.size = Vector2(_vp.size)
	_vp.add_child(c)
	material.set_shader_parameter(&"map_min_mi", mission.map_min)
	material.set_shader_parameter(&"map_max_mi", mission.map_max)
	# Do czasu wypalenia: tekstura żywa (bez mipmap).
	material.set_shader_parameter(&"map_tex", _vp.get_texture())
	material.set_shader_parameter(&"use_map", true)
	await RenderingServer.frame_post_draw
	var img: Image = _vp.get_texture().get_image()
	if img == null or img.is_empty():
		return
	img.generate_mipmaps()
	texture = ImageTexture.create_from_image(img)
	material.set_shader_parameter(&"map_tex", texture)
	_vp.queue_free()
	_vp = null


## Teren w kolorach ziemi widzianej z góry.
class GroundCanvas:
	extends Control

	const LAND: Color = Color(0.32, 0.42, 0.25)
	const LAND_ENEMY: Color = Color(0.36, 0.42, 0.26)
	const SEA: Color = Color(0.12, 0.2, 0.28)
	const FOREST: Color = Color(0.18, 0.28, 0.14)
	const RIVER: Color = Color(0.16, 0.26, 0.34)
	const TOWN: Color = Color(0.5, 0.47, 0.43)

	var mission: MissionData

	func _px(p: Vector2) -> Vector2:
		var mn: Vector2 = mission.map_min
		var mx: Vector2 = mission.map_max
		return Vector2((p.x - mn.x) / (mx.x - mn.x) * size.x, (mx.y - p.y) / (mx.y - mn.y) * size.y)

	func _line(pts: PackedVector2Array) -> PackedVector2Array:
		var out: PackedVector2Array = PackedVector2Array()
		for p: Vector2 in pts:
			out.append(_px(p))
		return out

	func _draw() -> void:
		var t: MissionTerrain = MissionTerrain.of(mission)
		draw_rect(Rect2(Vector2.ZERO, size), SEA)
		var home: PackedVector2Array = _line(t.coast_home)
		home.append(Vector2(-10, home[home.size() - 1].y))
		home.append(Vector2(-10, home[0].y))
		draw_colored_polygon(home, LAND)
		var enemy: PackedVector2Array = _line(t.coast_enemy)
		enemy.append(Vector2(size.x + 10, enemy[enemy.size() - 1].y))
		enemy.append(Vector2(size.x + 10, enemy[0].y))
		draw_colored_polygon(enemy, LAND_ENEMY)
		# Pas plaży wzdłuż brzegu (jasny, dobrze widoczny z wysoka).
		draw_polyline(_line(t.coast_home), Color(0.62, 0.6, 0.48), 3.0, true)
		draw_polyline(_line(t.coast_enemy), Color(0.62, 0.6, 0.48), 3.0, true)
		for f: PackedVector2Array in t.forests:
			draw_colored_polygon(_line(f), FOREST)
		var px_per_mi: float = size.x / (mission.map_max.x - mission.map_min.x)
		for r: PackedVector2Array in t.rivers:
			draw_polyline(_line(r), RIVER, maxf(2.0, 0.25 * px_per_mi), true)
		var rng: RandomNumberGenerator = RandomNumberGenerator.new()
		rng.seed = mission.terrain_seed + 7
		for f: MapFeatureData in mission.features:
			var p: Vector2 = _px(f.position)
			match f.kind:
				MapFeatureData.Kind.TOWN:
					# Miasto: plama zabudowy z kwartałami (promień ~1,5–3 mi).
					var r_mi: float = 1.2 + 1.2 * f.strength
					draw_circle(p, r_mi * px_per_mi, TOWN.darkened(0.15))
					for k: int in int(30 * f.strength):
						var o: Vector2 = Vector2(rng.randf_range(-1, 1), rng.randf_range(-1, 1)) * r_mi * 1.1 * px_per_mi
						var s: float = rng.randf_range(0.2, 0.5) * px_per_mi
						draw_rect(Rect2(p + o, Vector2(s, s)), TOWN.lightened(0.15))
				MapFeatureData.Kind.AIRFIELD, MapFeatureData.Kind.FIGHTERS:
					draw_circle(p, 1.0 * px_per_mi, Color(0.4, 0.46, 0.3))
					draw_line(p - Vector2(0.9, 0.3) * px_per_mi, p + Vector2(0.9, 0.3) * px_per_mi, Color(0.55, 0.55, 0.5), 0.15 * px_per_mi)
