shader_type spatial;
render_mode diffuse_burley, specular_disabled;

#include "res://Overlays/overlay.gdshaderinc"

void fragment() {
	// Vertex colours are given in sRGB.
	vec3 colour = mix(pow((COLOR.rgb + 0.055) / 1.055, vec3(2.4)), COLOR.rgb / 12.92, lessThan(COLOR.rgb, vec3(0.04045)));
	ALBEDO = mix(colour, muted(colour), overlay_share(FRAGCOORD.xy));
	ROUGHNESS = 1.0;
}
