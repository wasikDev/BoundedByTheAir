## Fizyka postaci w układzie kadłuba: grawitacja efektywna i równowaga.
##
## W układzie samolotu (nieinercjalnym) na postać działa:
##   g_eff = Rᵀg − a_cg − α×r − ω×(ω×r) − 2ω×v
## gdzie r to położenie względem środka ciężkości, v prędkość postaci
## względem kadłuba. W locie poziomym g_eff = (0, −g, 0).
class_name CrewMotion
extends RefCounted

## Zwykłe tarcie buta o podłogę i chwyt za uchwyt.
const MU_STANDING: float = 0.5
const MU_HOLDING: float = 1.2
## Poniżej tego docisku [m/s^2] postać traci kontakt (nieważkość / ujemne g).
const MIN_FLOOR_PRESS: float = 1.0


## Grawitacja efektywna w punkcie `r_from_cg` (układ samolotu).
static func effective_gravity(state: RigidState, r_from_cg: Vector3, v_rel: Vector3 = Vector3.ZERO) -> Vector3:
	var w: Vector3 = state.angular_velocity
	var g_body: Vector3 = state.basis().transposed() * FlightModel.GRAVITY_WORLD
	return g_body - state.accel_body - state.angular_accel.cross(r_from_cg) \
			- w.cross(w.cross(r_from_cg)) - 2.0 * w.cross(v_rel)


## Wynik oceny równowagi postaci stojącej na podłodze o normalnej `up`.
class Balance:
	## Docisk do podłogi [m/s^2] (dodatni = do podłogi).
	var floor_press: float = 0.0
	## Przyspieszenie poślizgu, którego tarcie nie równoważy [m/s^2].
	var slip: Vector3 = Vector3.ZERO
	## Składowa pozioma g_eff [m/s^2].
	var lateral: Vector3 = Vector3.ZERO
	var airborne: bool = false
	var slipping: bool = false


static func evaluate_balance(g_eff: Vector3, up: Vector3, holding: bool) -> Balance:
	var b: Balance = Balance.new()
	b.floor_press = -g_eff.dot(up)
	b.lateral = g_eff + up * b.floor_press
	if b.floor_press < MIN_FLOOR_PRESS:
		b.airborne = true
		return b
	var mu: float = MU_HOLDING if holding else MU_STANDING
	var limit: float = mu * b.floor_press
	var lat: float = b.lateral.length()
	if lat > limit:
		b.slipping = true
		b.slip = b.lateral * (1.0 - limit / lat)
	return b
