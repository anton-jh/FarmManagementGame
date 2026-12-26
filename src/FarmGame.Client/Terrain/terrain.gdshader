shader_type spatial;
render_mode diffuse_burley, specular_disabled;

#include "res://Overlays/overlay.gdshaderinc"
#include "res://Overlays/contours.gdshaderinc"

const int GROUND_COVER = 1;

const int COVERS = 6;
const int UNFARMED = 0;
const int STUBBLE = 1;
const int CULTIVATED = 2;
const int DRILLED = 3;
const int YOUNG_CROP = 4;
const int RIPE_CROP = 5;

// Red: the pixel's cover.
uniform sampler2D ground : filter_nearest, repeat_disable;
// Red: the field's work direction as a share of a half turn. Green: a shade that sets fields apart.
uniform sampler2D fields : filter_nearest, repeat_disable;
uniform vec3 cover_colours[COVERS] : source_color;
// Alpha 0 where the cover isn't part of the overlay. Colours are zero there too, so they blend correctly.
uniform vec4 overlay_colours[COVERS] : source_color;

// One texel per point of the height grid.
uniform sampler2D heights : filter_linear, repeat_disable;
uniform float height_spacing_metres;
const int MOST_HEIGHT_STEPS = 16;
uniform vec3 height_colours[MOST_HEIGHT_STEPS] : source_color;
uniform int height_steps;
uniform float height_from;
uniform float height_step_metres;

// Position in the tile, in map pixels.
varying vec2 px;
varying vec3 world;

float hash(vec2 p) {
	p = fract(p * vec2(0.1031, 0.1030));
	p += dot(p, p.yx + 33.33);
	return fract((p.x + p.y) * p.x);
}

float noise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), f.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), f.x), f.y);
}

ivec2 texel(ivec2 cell) {
	return clamp(cell + 1, ivec2(0), textureSize(ground, 0) - 1);
}

int cover_at(ivec2 cell) {
	return int(texelFetch(ground, texel(cell), 0).r * 255.0 + 0.5);
}

// Lines along the work direction, fading out before they get too fine to draw.
float rows(vec2 metres, float direction, float spacing) {
	float angle = direction * PI;
	float across = dot(metres, vec2(-sin(angle), cos(angle))) / spacing;
	float fade = 1.0 - smoothstep(0.15, 0.5, fwidth(across));
	return sin(across * TAU) * fade;
}

vec3 natural(ivec2 cell) {
	int cover = cover_at(cell);
	vec3 colour = cover_colours[cover];
	if (cover == UNFARMED) {
		return colour * (0.94 + 0.12 * noise(world.xz / 35.0));
	}
	vec2 field = texelFetch(fields, texel(cell), 0).rg;
	colour *= 0.94 + 0.12 * field.g;
	if (cover == CULTIVATED) {
		colour *= 1.0 + 0.07 * rows(world.xz, field.r, 1.5);
	} else if (cover == STUBBLE) {
		colour *= 1.0 + 0.03 * rows(world.xz, field.r, 9.0);
	} else if (cover == DRILLED) {
		colour *= 1.0 + 0.05 * rows(world.xz, field.r, 3.0);
	} else {
		colour *= 1.0 + 0.03 * rows(world.xz, field.r, 12.0);
	}
	return colour * (0.97 + 0.06 * noise(world.xz / 9.0));
}

void vertex() {
	px = UV;
	world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	// Blend neighbouring pixels along a slightly uneven line so the grid doesn't show.
	vec2 uneven = vec2(noise(world.xz * 0.9), noise(world.xz * 0.9 + 57.0)) - 0.5;
	vec2 p = px - 0.5 + uneven;
	ivec2 cell = ivec2(floor(p));
	vec2 f = smoothstep(0.15, 0.85, fract(p));
	vec3 colour = mix(
		mix(natural(cell), natural(cell + ivec2(1, 0)), f.x),
		mix(natural(cell + ivec2(0, 1)), natural(cell + ivec2(1, 1)), f.x), f.y);

	float covered = overlay_share(FRAGCOORD.xy);
	if (covered > 0.0) {
		vec3 information = muted(colour);
		if (overlay == GROUND_COVER) {
			vec4 over = mix(
				mix(overlay_colours[cover_at(cell)], overlay_colours[cover_at(cell + ivec2(1, 0))], f.x),
				mix(overlay_colours[cover_at(cell + ivec2(0, 1))], overlay_colours[cover_at(cell + ivec2(1, 1))], f.x), f.y);
			information = mix(information, over.rgb / max(over.a, 0.001), over.a);
		} else {
			float height = smooth_height(heights, world.xz / height_spacing_metres);
			int step = clamp(int(floor((height - height_from) / height_step_metres)), 0, height_steps - 1);
			information = mix(height_colours[step], vec3(1.0), 0.75 * contour_line(height, height_step_metres));
		}
		colour = mix(colour, information, covered);
	}
	ALBEDO = colour;
	ROUGHNESS = 1.0;
}
