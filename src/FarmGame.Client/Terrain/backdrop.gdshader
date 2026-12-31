shader_type spatial;
render_mode unshaded, shadows_disabled;

// The light at this time of day compared with plain daylight.
global uniform vec3 light_tint;

#include "res://Overlays/contours.gdshaderinc"

// Heights over the whole backdrop, the map included; the first texel is at "corner".
uniform sampler2D heights : filter_linear, repeat_disable;
uniform vec2 corner;
uniform float texel_metres;
uniform vec2 map_size;
uniform float fade_metres;
uniform float step_metres;
uniform vec3 ground_colour : source_color;
uniform vec3 line_colour : source_color;

varying vec2 ground;

void vertex() {
	ground = VERTEX.xz;
}

void fragment() {
	float height = smooth_height(heights, (ground - corner) / texel_metres);
	float away = distance(ground, clamp(ground, vec2(0.0), map_size));
	// The outermost part is the plain background colour, so the backdrop has no visible end.
	float near = 1.0 - smoothstep(0.3, 0.95, away / fade_metres);
	ALBEDO = mix(ground_colour, line_colour, contour_line(height, step_metres) * near) * light_tint;
}
