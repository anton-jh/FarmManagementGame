shader_type spatial;
// Godot draws alpha to coverage with the see-through things, which hide nothing behind them unless told to.
render_mode diffuse_burley, specular_disabled, cull_disabled, alpha_to_coverage, depth_draw_always, vertex_lighting;

#include "res://Plants/tree.gdshaderinc"

// Red: brightness, 0.5 for the tree's own colour. Green: opacity.
uniform sampler2DArray pictures : filter_linear_mipmap, repeat_disable;

varying vec3 crown_normal;
varying flat float picture;

// VERTEX is the corner of a twig, CUSTOM0 where it draws back to. UV2.y is its picture.
void vertex() {
	VERTEX = mix(CUSTOM0.xyz, VERTEX, leafy_share(CAMERA_POSITION_WORLD, MODEL_MATRIX[3].xyz));
	crown_normal = (MODELVIEW_MATRIX * vec4(NORMAL, 0.0)).xyz;
	picture = UV2.y;
}

void fragment() {
	vec2 twig = texture(pictures, vec3(UV, picture)).rg;
	vec3 colour = from_srgb(COLOR.rgb) * 2.0 * twig.r;
	ALBEDO = mix(colour, muted(colour), overlay_share(FRAGCOORD.xy));
	// Lit by where it is in the crown, not by how the twig is turned.
	NORMAL = normalize(crown_normal);
	ROUGHNESS = 1.0;
	ALPHA = twig.g;
	ALPHA_SCISSOR_THRESHOLD = 0.4;
	ALPHA_ANTIALIASING_EDGE = 0.3;
	ALPHA_TEXTURE_COORDINATE = UV * vec2(textureSize(pictures, 0).xy);
}
