shader_type spatial;
render_mode diffuse_burley, specular_disabled;

#include "res://Overlays/overlay.gdshaderinc"
#include "res://Shapes/glow.gdshaderinc"

void fragment() {
	vec3 colour = from_srgb(COLOR.rgb);
	ALBEDO = mix(colour, muted(colour), overlay_share(FRAGCOORD.xy));
	EMISSION = glow(UV, UV2, 0.0, 0.0);
	ROUGHNESS = 1.0;
}
