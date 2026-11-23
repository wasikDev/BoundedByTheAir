## Stan 6DOF samolotu.
##
## Pozycja w świecie w podwójnej precyzji (DVec3), układ świata lokalnie
## płaski: Y w górę (wysokość nad poziomem morza), X wschód, -Z północ.
## Prędkość liniowa w układzie świata, prędkość kątowa w układzie samolotu.
class_name RigidState
extends RefCounted

var position: DVec3 = DVec3.new()
var velocity: Vector3 = Vector3.ZERO
var orientation: Quaternion = Quaternion.IDENTITY
var angular_velocity: Vector3 = Vector3.ZERO
## Wyniki ostatniego kroku (do przyrządów, załogi i testów):
## przyspieszenie środka ciężkości (inercjalne) w układzie samolotu,
var accel_body: Vector3 = Vector3.ZERO
## przyspieszenie kątowe w układzie samolotu.
var angular_accel: Vector3 = Vector3.ZERO


func basis() -> Basis:
	return Basis(orientation)


func altitude() -> float:
	return position.y


func copy() -> RigidState:
	var s: RigidState = RigidState.new()
	s.position = position.copy()
	s.velocity = velocity
	s.orientation = orientation
	s.angular_velocity = angular_velocity
	s.accel_body = accel_body
	s.angular_accel = angular_accel
	return s
