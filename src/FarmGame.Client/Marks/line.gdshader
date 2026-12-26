shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled, depth_draw_never;

#include "res://Overlays/overlay.gdshaderinc"

// A line of constant width on screen. NORMAL is the line's direction, UV which corner of the piece this is,
// UV2.x how far along the line it is in metres.
uniform vec3 colour : source_color;
uniform float width_px;
// Length of a dash and the gap after it together; 0 for a solid line.
uniform float dash_metres;
// Belongs to the overlay, so it is hidden where the real ground shows.
uniform bool on_overlay = false;
// Drawn this much closer to the camera than it is, so the ground and crops beside it don't cover it.
uniform float lift_metres;

vec4 project(mat4 modelview, mat4 projection, vec3 at) {
	vec3 view = (modelview * vec4(at, 1.0)).xyz;
	return projection * vec4(view * (1.0 - lift_metres / length(view)), 1.0);
}

void vertex() {
	vec4 here = project(MODELVIEW_MATRIX, PROJECTION_MATRIX, VERTEX);
	vec4 ahead = project(MODELVIEW_MATRIX, PROJECTION_MATRIX, VERTEX + NORMAL);
	vec2 along = normalize((ahead.xy / ahead.w - here.xy / here.w) * VIEWPORT_SIZE);
	vec2 offset = (vec2(-along.y, along.x) * UV.x + along * UV.y) * width_px * 0.5;
	here.xy += offset / VIEWPORT_SIZE * 2.0 * here.w;
	POSITION = here;
}

void fragment() {
	if (on_overlay && overlay_share(FRAGCOORD.xy) < 0.5) {
		discard;
	}
	if (dash_metres > 0.0 && fract(UV2.x / dash_metres) > 0.55) {
		discard;
	}
	ALBEDO = colour;
	// Any use of alpha draws the edge and then the line over it, in the order of their priorities.
	ALPHA = 1.0;
}
