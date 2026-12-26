// Wspólne dla gruntu wysepek (wyspy.gdshader) i kępek trawy przy bazie (trawa.gdshader): te same plamy trawy i piachu z tego samego szumu.
uniform sampler2D szum_s : filter_linear_mipmap_anisotropic, repeat_enable;
uniform vec2 przesuniecie = vec2(0.0);   // początek układu świata (pływający początek)

/// Prześwit koralowego piachu w runie: 0 trawa … 1 piach. nm = szum ~2 m, nf = szum ~30 cm (strzępi brzeg plamy).
float piach_w_runie(float nm, float nf) {
	return smoothstep(0.52, 0.64, nm + (nf - 0.5) * 0.34);
}
