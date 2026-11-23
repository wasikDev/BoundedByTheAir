## Przeliczniki jednostek. Wewnątrz symulacji zawsze SI;
## przyrządy i dane historyczne w jednostkach z epoki przechodzą tędy.
class_name Units
extends RefCounted

const FT_TO_M: float = 0.3048
const MPH_TO_MS: float = 0.44704
const KT_TO_MS: float = 1852.0 / 3600.0
const LB_TO_KG: float = 0.45359237
const INHG_TO_PA: float = 3386.389
const USGAL_TO_L: float = 3.785411784
const SQFT_TO_SQM: float = FT_TO_M * FT_TO_M
const HP_TO_W: float = 745.69987
const ZERO_C_IN_K: float = 273.15


static func ft_to_m(ft: float) -> float:
	return ft * FT_TO_M


static func m_to_ft(m: float) -> float:
	return m / FT_TO_M


static func mph_to_ms(mph: float) -> float:
	return mph * MPH_TO_MS


static func ms_to_mph(ms: float) -> float:
	return ms / MPH_TO_MS


static func kt_to_ms(kt: float) -> float:
	return kt * KT_TO_MS


static func lb_to_kg(lb: float) -> float:
	return lb * LB_TO_KG


static func kg_to_lb(kg: float) -> float:
	return kg / LB_TO_KG


static func inhg_to_pa(inhg: float) -> float:
	return inhg * INHG_TO_PA


static func pa_to_inhg(pa: float) -> float:
	return pa / INHG_TO_PA


static func usgal_to_l(gal: float) -> float:
	return gal * USGAL_TO_L


static func hp_to_w(hp: float) -> float:
	return hp * HP_TO_W


static func c_to_k(c: float) -> float:
	return c + ZERO_C_IN_K


static func k_to_c(k: float) -> float:
	return k - ZERO_C_IN_K


static func f_to_c(f: float) -> float:
	return (f - 32.0) * 5.0 / 9.0
