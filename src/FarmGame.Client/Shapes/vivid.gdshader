shader_type spatial;

#include "res://Shapes/srgb.gdshaderinc"

void fragment() {
	ALBEDO = from_srgb(COLOR.rgb);
	// The alpha of a vertex colour is its gloss.
	ROUGHNESS = mix(1.0, 0.28, COLOR.a);
	SPECULAR = mix(0.15, 0.55, COLOR.a);
}
