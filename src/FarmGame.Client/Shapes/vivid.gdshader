shader_type spatial;

#include "res://Shapes/glow.gdshaderinc"

// 1 while they are on.
instance uniform float lamps = 0.0;
instance uniform float beacons = 0.0;

void fragment() {
	ALBEDO = from_srgb(COLOR.rgb);
	EMISSION = glow(UV, UV2, lamps, beacons);
	// The alpha of a vertex colour is its gloss.
	ROUGHNESS = mix(1.0, 0.28, COLOR.a);
	SPECULAR = mix(0.15, 0.55, COLOR.a);
}
