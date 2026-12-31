shader_type spatial;
render_mode diffuse_burley, specular_disabled;

#include "res://Overlays/overlay.gdshaderinc"
#include "res://Shapes/srgb.gdshaderinc"

void fragment() {
	vec3 colour = from_srgb(COLOR.rgb);
	ALBEDO = mix(colour, muted(colour), overlay_share(FRAGCOORD.xy));
	ROUGHNESS = 1.0;
}
