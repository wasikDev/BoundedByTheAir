## Geometria wnętrza kadłuba w układzie samolotu (= układ przestrzeni
## fizyki kadłuba). Z tych samych prostopadłościanów powstają kolizje
## (HullSpace) i grafika wnętrza, więc nie mogą się rozjechać.
## Do tego grafika bez kolizji: poszycie kadłuba (przekrój zmienny wzdłuż
## osi, wręgi, podłużnice, okna, obicia) i grodzie z drzwiami.
class_name InteriorData
extends SimData

## Rodzaj bryły: decyduje o kolorze, kształcie (BOMB i OXYGEN to kapsuły)
## i o kolizji (patrz InteriorBuilder.has_collision).
## HIDDEN: tylko kolizja (ściany i sufit; widać poszycie kadłuba).
## DETAIL: tylko grafika (karabiny, mechanizmy, obudowy).
enum BoxKind { STRUCTURE, CATWALK, HANDHOLD, SEAT, GLASS, HIDDEN, PADDING, WOOD, METAL, EQUIPMENT, OXYGEN, BOMB, DETAIL }

@export var box_names: PackedStringArray = PackedStringArray()
@export var box_centers: PackedVector3Array = PackedVector3Array()
@export var box_sizes: PackedVector3Array = PackedVector3Array()
## BoxKind dla każdego prostopadłościanu.
@export var box_kinds: PackedInt32Array = PackedInt32Array()
## Opcjonalnie: obrót bryły w stopniach (XYZ, Euler) i własny kolor
## (alfa 0 = kolor rodzaju). Krótsze tablice = bez obrotu / kolor domyślny.
@export var box_rotations_deg: PackedVector3Array = PackedVector3Array()
@export var box_colors: PackedColorArray = PackedColorArray()
## Stanowiska: nazwa, pozycja siedziska (punkt bioder) i kierunek patrzenia (yaw w stopniach, 0 = -Z).
@export var station_names: PackedStringArray = PackedStringArray()
@export var station_positions: PackedVector3Array = PackedVector3Array()
@export var station_yaw_deg: PackedFloat32Array = PackedFloat32Array()
## Nazwy stanowisk dla gracza (podpowiedź "F: ...").
@export var station_titles: PackedStringArray = PackedStringArray()
## Gdzie trzeba stanąć, żeby zająć stanowisko (np. właz do nosa); pusta
## tablica albo NAN.x = sama pozycja stanowiska. Tam też się wstaje.
@export var station_access: PackedVector3Array = PackedVector3Array()
## Punkt, w który trzeba wycelować, żeby usiąść (F): małe pole na siedzisku,
## a przy stanowiskach stojących na uchwytach karabinu; NAN.x lub brak
## wpisu = pozycja stanowiska (siedzisko). Pole to kula SEAT_PICK_RADIUS_M.
@export var station_pick: PackedVector3Array = PackedVector3Array()
## Strefy wspinania (otwór w pokładzie z drabinką, stopnie): środek
## i rozmiar prostopadłościanu. W środku postać nie spada, W/S = góra/dół.
@export var climb_centers: PackedVector3Array = PackedVector3Array()
@export var climb_sizes: PackedVector3Array = PackedVector3Array()
## Karabiny ruchome .50 (FlexibleGun): nazwa węzła, czop mocowania,
## kierunek spoczynkowy, ograniczenia (yaw min, yaw max, pitch min,
## pitch max w stopniach), stanowisko obsługi ("" = nieobsadzany), odstęp
## luf (0 = pojedynczy) i długość słupka mocowania w dół od czopa.
@export var gun_names: PackedStringArray = PackedStringArray()
@export var gun_pivots: PackedVector3Array = PackedVector3Array()
@export var gun_rest_dirs: PackedVector3Array = PackedVector3Array()
@export var gun_limits_deg: PackedVector4Array = PackedVector4Array()
@export var gun_stations: PackedStringArray = PackedStringArray()
@export var gun_twin_spacing: PackedFloat32Array = PackedFloat32Array()
@export var gun_post_len: PackedFloat32Array = PackedFloat32Array()
## Wylot skrzynki amunicji, do którego idzie rynna taśmy (NAN.x = brak).
@export var gun_feed_points: PackedVector3Array = PackedVector3Array()
## Długość karabinu [m] (1.45 = .50 AN/M2, 1.0 = .30); brak = 1.45.
@export var gun_length_m: PackedFloat32Array = PackedFloat32Array()
## Mocowanie karabinu: x = rodzaj (FlexibleGun.MOUNT_*: 0 czop z widełkami,
## 1 gniazdo kulowe w oszkleniu, 2 poprzeczka od burty do burty), y = wymiar
## (gniazdo: odległość od komory zamka do kuli wzdłuż lufy; poprzeczka:
## połowa szerokości). Brak wpisu = czop.
@export var gun_mounts: PackedVector2Array = PackedVector2Array()
## Oko strzelca przy karabinie w spoczynku (układ kadłuba), gdy nie patrzy
## przez pierścień na karabinie (ogon: nad płytą pancerną przez okienko).
## NAN.x lub brak wpisu = za pierścieniem celownika.
@export var gun_eyes: PackedVector3Array = PackedVector3Array()
## Przekrój poszycia (superelipsa) w punktach wzdłuż osi z: środek w pionie,
## półszerokość i półwysokość [m]; między punktami interpolacja liniowa.
@export var shell_z: PackedFloat32Array = PackedFloat32Array()
@export var shell_center_y: PackedFloat32Array = PackedFloat32Array()
@export var shell_half_width: PackedFloat32Array = PackedFloat32Array()
@export var shell_half_height: PackedFloat32Array = PackedFloat32Array()
@export var shell_exponent: float = 2.4
## Okna w poszyciu: (z0, z1, kąt0, kąt1), kąt w stopniach od góry, + w prawo.
@export var shell_windows: PackedVector4Array = PackedVector4Array()
## Obszary poszycia z pikowanym obiciem: (z0, z1, kąt0, kąt1).
@export var shell_padding: PackedVector4Array = PackedVector4Array()
## Obszary malowane na oliwkowo (kokpit, nos), reszta: zielony podkład.
@export var shell_olive: PackedVector4Array = PackedVector4Array()
## Obszary bez poszycia (z0, z1, kąt0, kąt1): tam ściany buduje osobny
## moduł (kabina pilotów w Cockpit), więc skóra, wręgi i okna są pomijane.
@export var shell_hidden: PackedVector4Array = PackedVector4Array()
## Grodzie (grafika): (z, szerokość drzwi, górna krawędź drzwi, górna krawędź grodzi).
@export var bulkheads: PackedVector4Array = PackedVector4Array()
## 1 = gródź obita pikowaniem.
@export var bulkhead_padded: PackedInt32Array = PackedInt32Array()
## Gdzie pojawia się załogant gracza.
@export var spawn_position: Vector3 = Vector3.ZERO
## Model całego kadłuba ze stanowiskami (glTF w układzie samolotu,
## FuselageModel): zastępuje proceduralne poszycie, grodzie i bryły-detale
## (zostają z nich tylko kolizje); pusty = wnętrze proceduralne.
@export var fuselage_model_path: String = ""
## Szerokość poszycia (|x| od osi do skóry) na siatce z/y: z = skin_z0 +
## i*skin_dz, y = skin_y0 + j*skin_dy, wartości [i*skin_ny + j]; -1 = brak.
@export var skin_z0: float = 0.0
@export var skin_dz: float = 0.25
@export var skin_y0: float = 0.0
@export var skin_dy: float = 0.1
@export var skin_ny: int = 0
@export var skin_half_widths: PackedFloat32Array = PackedFloat32Array()
## Lampy wnętrza (z wzdłuż osi; y = 0.7 m).
@export var light_z: PackedFloat32Array = PackedFloat32Array([-6.3, -5.0, 0.5, 3.5, 7.0, 12.5])
## Model pomieszczenia radiooperatora (glTF, RadioRoom); pusty = brak.
@export var radio_model_path: String = ""
## Model komory bombowej (glTF w układzie samolotu, BombBay); pusty = brak.
@export var bombbay_model_path: String = ""
## Obrys kadłuba z zewnątrz (do grafiki zewnętrznej): środek i rozmiar.
@export var exterior_center: Vector3 = Vector3.ZERO
@export var exterior_size: Vector3 = Vector3.ONE


func validate() -> PackedStringArray:
	var errors: PackedStringArray = super.validate()
	var n: int = box_centers.size()
	if box_sizes.size() != n or box_kinds.size() != n or box_names.size() != n:
		errors.append("%s: tablice boxów mają różne długości" % _label())
	if station_positions.size() != station_names.size() or station_yaw_deg.size() != station_names.size():
		errors.append("%s: tablice stanowisk mają różne długości" % _label())
	for i: int in mini(n, box_sizes.size()):
		var s: Vector3 = box_sizes[i]
		if s.x <= 0.0 or s.y <= 0.0 or s.z <= 0.0:
			errors.append("%s: box %d ma niedodatni rozmiar" % [_label(), i])
	var m: int = shell_z.size()
	if shell_center_y.size() != m or shell_half_width.size() != m or shell_half_height.size() != m:
		errors.append("%s: tablice przekroju poszycia mają różne długości" % _label())
	for i: int in range(1, m):
		if shell_z[i] <= shell_z[i - 1]:
			errors.append("%s: shell_z nie rośnie" % _label())
	if bulkhead_padded.size() != bulkheads.size():
		errors.append("%s: bulkhead_padded ma inną długość niż bulkheads" % _label())
	var g: int = gun_names.size()
	if gun_pivots.size() != g or gun_rest_dirs.size() != g or gun_limits_deg.size() != g \
			or gun_stations.size() != g or gun_twin_spacing.size() != g or gun_post_len.size() != g:
		errors.append("%s: tablice karabinów mają różne długości" % _label())
	for st: String in gun_stations:
		if st != "" and not station_names.has(st):
			errors.append("%s: karabin na nieznanym stanowisku %s" % [_label(), st])
	return errors


func gun_feed(i: int) -> Vector3:
	return gun_feed_points[i] if i < gun_feed_points.size() else Vector3(NAN, 0.0, 0.0)


func gun_eye(i: int) -> Vector3:
	return gun_eyes[i] if i < gun_eyes.size() else Vector3(NAN, 0.0, 0.0)


func gun_mount(i: int) -> Vector2:
	return gun_mounts[i] if i < gun_mounts.size() else Vector2.ZERO


func gun_length(i: int) -> float:
	return gun_length_m[i] if i < gun_length_m.size() else 1.45


## Przekrój poszycia w punkcie z: (środek y, półszerokość, półwysokość).
func shell_section(z: float) -> Vector3:
	var n: int = shell_z.size()
	if n == 0:
		return Vector3(0.0, 1.0, 1.0)
	if z <= shell_z[0]:
		return Vector3(shell_center_y[0], shell_half_width[0], shell_half_height[0])
	for i: int in range(1, n):
		if z <= shell_z[i]:
			var t: float = inverse_lerp(shell_z[i - 1], shell_z[i], z)
			return Vector3(lerpf(shell_center_y[i - 1], shell_center_y[i], t),
					lerpf(shell_half_width[i - 1], shell_half_width[i], t),
					lerpf(shell_half_height[i - 1], shell_half_height[i], t))
	return Vector3(shell_center_y[n - 1], shell_half_width[n - 1], shell_half_height[n - 1])


## Punkt poszycia (układ kadłuba) dla z i kąta od góry [rad].
func shell_point(z: float, angle: float) -> Vector3:
	var sec: Vector3 = shell_section(z)
	var e: float = 2.0 / shell_exponent
	var s: float = sin(angle)
	var c: float = cos(angle)
	return Vector3(sec.y * signf(s) * pow(absf(s), e), sec.x + sec.z * signf(c) * pow(absf(c), e), z)


func box_rotation(i: int) -> Vector3:
	return box_rotations_deg[i] if i < box_rotations_deg.size() else Vector3.ZERO


func box_color(i: int) -> Color:
	return box_colors[i] if i < box_colors.size() else Color(0, 0, 0, 0)


## Promień pola siadania [m]: tyle, co siedzisko. Pola różnych stanowisk
## nie nachodzą na siebie (test_station_pick).
const SEAT_PICK_RADIUS_M: float = 0.2


## Środek pola siadania (patrz station_pick).
func pick_point(i: int) -> Vector3:
	if i < station_pick.size() and not is_nan(station_pick[i].x):
		return station_pick[i]
	return station_positions[i]


## Punkt, w którym stoi się przy stanowisku (wejście / wyjście).
func access_point(i: int) -> Vector3:
	if i < station_access.size() and not is_nan(station_access[i].x):
		return station_access[i]
	return station_positions[i]


## |x| poszycia w (z, y), interpolowane z siatki; -1 = brak danych
## (poza siatką, nad sufitem lub pod dnem).
func skin_half_width(z: float, y: float) -> float:
	if skin_ny <= 0 or skin_half_widths.is_empty():
		return -1.0
	var nz: int = skin_half_widths.size() / skin_ny
	var fi: float = (z - skin_z0) / skin_dz
	var fj: float = (y - skin_y0) / skin_dy
	if fi < 0.0 or fj < 0.0 or fi > nz - 1 or fj > skin_ny - 1:
		return -1.0
	var i0: int = mini(int(fi), nz - 2)
	var j0: int = mini(int(fj), skin_ny - 2)
	var ti: float = fi - i0
	var tj: float = fj - j0
	var out: float = 0.0
	for di: int in 2:
		for dj: int in 2:
			var v: float = skin_half_widths[(i0 + di) * skin_ny + j0 + dj]
			if v < 0.0:
				return -1.0
			out += v * (ti if di == 1 else 1.0 - ti) * (tj if dj == 1 else 1.0 - tj)
	return out


func in_climb_zone(p: Vector3) -> bool:
	for i: int in mini(climb_centers.size(), climb_sizes.size()):
		var d: Vector3 = (p - climb_centers[i]).abs()
		var h: Vector3 = 0.5 * climb_sizes[i]
		if d.x <= h.x and d.y <= h.y and d.z <= h.z:
			return true
	return false


func station_title(i: int) -> String:
	return station_titles[i] if i < station_titles.size() else station_names[i]


func station_index(station: StringName) -> int:
	return station_names.find(String(station))
