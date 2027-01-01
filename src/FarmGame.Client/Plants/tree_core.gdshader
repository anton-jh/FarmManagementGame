shader_type spatial;
render_mode diffuse_burley, specular_disabled;

#include "res://Plants/tree.gdshaderinc"

// The shadow is between the core and the whole crown, so it has the crown's size without darkening the leaves.
const float SHADOW_SHARE = 0.5;

varying flat float light;

// VERTEX is for a tree with its leaves, CUSTOM0 without. UV2.x is how bright it is behind the leaves.
void vertex() {
	float leafy = IN_SHADOW_PASS ? SHADOW_SHARE : leafy_share(CAMERA_POSITION_WORLD, MODEL_MATRIX[3].xyz);
	VERTEX = mix(CUSTOM0.xyz, VERTEX, leafy);
	light = mix(1.0, UV2.x, leafy);
}

void fragment() {
	vec3 colour = from_srgb(COLOR.rgb) * light;
	ALBEDO = mix(colour, muted(colour), overlay_share(FRAGCOORD.xy));
	ROUGHNESS = 1.0;
}
