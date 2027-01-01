shader_type spatial;
render_mode diffuse_burley, specular_disabled;

#include "res://Overlays/overlay.gdshaderinc"
#include "res://Overlays/contours.gdshaderinc"
#include "res://Crops/crop_colour.gdshaderinc"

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
// Blue: how far the pixel is from the field's edge, 4 to a pixel.
uniform sampler2D fields : filter_nearest, repeat_disable;
// Repeating noise, from 0 to 1.
uniform sampler2D patch_noise : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D grain_noise : filter_linear_mipmap_anisotropic, repeat_enable;
uniform vec3 cover_colours[COVERS] : source_color;
uniform vec3 verge_colour : source_color;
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

// What the noise is at this place, read once for all the pixels blended here.
struct Noise {
	float broad;
	float patches;
	float grain;
	float fine;
};

vec3 natural(ivec2 cell, Noise n) {
	int cover = cover_at(cell);
	vec3 colour = cover_colours[cover];
	if (cover == UNFARMED) {
		// Lusher and drier stretches of grass.
		colour = mix(colour * vec3(0.84, 0.93, 0.82), colour * vec3(1.2, 1.08, 1.02), smoothstep(0.25, 0.75, n.broad * 0.6 + n.patches * 0.4));
		return colour * (0.86 + 0.28 * mix(n.grain, n.fine, 0.4));
	}
	vec3 field = texelFetch(fields, texel(cell), 0).rgb;
	float edge_px = field.b * 255.0 / 4.0;
	// Where vehicles turn, rows are less clear and the ground is a little darker.
	float inside = smoothstep(8.0, 14.0, edge_px + 5.0 * (n.patches - 0.5));
	if (cover == YOUNG_CROP) {
		colour = young_crop_colour(colour, field.g, n.patches);
	} else if (cover == RIPE_CROP) {
		colour = ripe_crop_colour(colour, field.g, n.patches);
	} else {
		colour *= 0.92 + 0.16 * field.g;
	}
	colour *= mix(0.95, 1.0, inside);
	float lines = mix(0.35, 1.0, inside);
	if (cover == CULTIVATED) {
		colour *= 0.86 + 0.28 * n.patches;
		colour *= 0.74 + 0.52 * mix(n.grain, n.fine, 0.35);
		colour *= 1.0 + lines * (0.09 * rows(world.xz, field.r, 1.5) + 0.035 * rows(world.xz, field.r, 12.0));
	} else if (cover == DRILLED) {
		colour *= 0.9 + 0.2 * n.patches;
		colour *= 0.86 + 0.28 * mix(n.grain, n.fine, 0.5);
		colour *= 1.0 + lines * (0.07 * rows(world.xz, field.r, 1.0) + 0.04 * rows(world.xz, field.r, 12.0));
	} else if (cover == STUBBLE) {
		// Straw lies in swaths, and each pass shines the other way.
		colour *= 0.94 + 0.12 * n.patches;
		colour *= 0.84 + 0.32 * mix(n.grain, n.fine, 0.6);
		colour *= 1.0 + lines * (0.06 * rows(world.xz, field.r, 18.0) + 0.05 * rows(world.xz, field.r, 9.0) + 0.05 * rows(world.xz, field.r, 0.8));
	} else if (cover == YOUNG_CROP) {
		colour *= 0.9 + 0.2 * mix(n.grain, n.fine, 0.5);
		colour *= 1.0 + lines * (0.07 * rows(world.xz, field.r, 1.0) + 0.03 * rows(world.xz, field.r, 24.0));
	} else {
		colour *= 0.9 + 0.2 * mix(n.grain, n.fine, 0.5);
		colour *= 1.0 + 0.025 * rows(world.xz, field.r, 24.0);
	}
	// Grass grows into the outermost metre or so.
	float verge = 1.0 - smoothstep(0.6, 2.0, edge_px + 1.6 * (n.grain - 0.5));
	return mix(colour, verge_colour * (0.86 + 0.28 * n.grain), 0.75 * verge);
}

void vertex() {
	px = UV;
	world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	// Blend neighbouring pixels along a slightly uneven line so the grid doesn't show.
	Noise n;
	n.broad = texture(patch_noise, world.xz / 1900.0).r;
	n.patches = texture(patch_noise, patch_place(world.xz)).r;
	n.grain = texture(grain_noise, world.xz / 41.0).r;
	n.fine = texture(grain_noise, world.xz / 13.0 + 0.61).r;
	vec2 uneven = 1.3 * (vec2(n.grain, texture(grain_noise, world.xz / 41.0 + 0.43).r) - 0.5);
	vec2 p = px - 0.5 + uneven;
	ivec2 cell = ivec2(floor(p));
	vec2 f = smoothstep(0.15, 0.85, fract(p));
	vec3 colour = mix(
		mix(natural(cell, n), natural(cell + ivec2(1, 0), n), f.x),
		mix(natural(cell + ivec2(0, 1), n), natural(cell + ivec2(1, 1), n), f.x), f.y);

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
