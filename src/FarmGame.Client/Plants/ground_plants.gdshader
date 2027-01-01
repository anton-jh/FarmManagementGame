shader_type spatial;
// Godot draws alpha to coverage with the see-through things, which hide nothing behind them unless told to.
render_mode diffuse_burley, specular_disabled, cull_disabled, alpha_to_coverage, depth_draw_always;

#include "res://Overlays/overlay.gdshaderinc"
#include "res://Plants/plant_colour.gdshaderinc"

const int UNFARMED = 0;
const int YOUNG_CROP = 4;
const int RIPE_CROP = 5;

const float GRASS_METRES = 0.35;
const float YOUNG_METRES = 0.4;
const float RIPE_METRES = 0.95;
const float WIDTH_PX = 1.3;
// How much wider the plants get that are left where there are fewer.
const float THINNED_WIDTH = 1.6;

uniform sampler2D ground : filter_nearest, repeat_disable;
uniform sampler2D fields : filter_nearest, repeat_disable;
uniform sampler2D heights : filter_linear, repeat_disable;
uniform sampler2D patch_noise : filter_linear_mipmap, repeat_enable;
// Red: brightness, 0.5 for the plant's own colour. Green: opacity. First the young crop, then the ripe one, then grass.
uniform sampler2DArray pictures : filter_linear_mipmap, repeat_disable;
uniform int pictures_per_kind;
uniform vec3 grass_base : source_color;
uniform vec3 young_colour : source_color;
uniform vec3 ripe_colour : source_color;
// The tile's first map pixel, and the size of a map pixel.
uniform ivec2 tile_corner_px;
uniform float metres_per_pixel;
uniform float height_spacing_px;
// Distances from the camera: where plants get fewer, and where the last ones sink into the ground.
uniform vec2 thinning_metres;
uniform vec2 sinking_metres;
uniform vec2 grass_thinning_metres;
uniform vec2 grass_sinking_metres;

varying flat vec3 colour;
varying flat float picture;
// How much of the pictures' light and dark shows.
varying flat float contrast;

// Four numbers from 0 to 1 that always belong to this map pixel.
vec4 random_of(ivec2 cell) {
	uvec4 v = uvec4(uint(cell.x), uint(cell.y), uint(cell.x) ^ 0x9e3779b9u, uint(cell.y) + 0x7f4a7c15u) * 1664525u + 1013904223u;
	v += v.yzxy * v.wxyz;
	v ^= v >> 16u;
	v += v.yzxy * v.wxyz;
	return vec4(v >> 8u) / 16777215.0;
}

float ground_height(vec2 metres) {
	vec2 grid = metres / (metres_per_pixel * height_spacing_px);
	return texture(heights, (grid + 0.5) / vec2(textureSize(heights, 0))).r;
}

// VERTEX is the middle of the plant's map pixel. UV is the corner of the face: -0.5 to 0.5 across, 0 to 1 up.
// UV2.x is which of the two faces it is, UV2.y whether the plant is left where there are fewer.
void vertex() {
	vec2 root = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xz;
	ivec2 cell = ivec2(floor(root / metres_per_pixel));
	ivec2 texel = cell - tile_corner_px + 1;
	int cover = int(texelFetch(ground, texel, 0).r * 255.0 + 0.5);
	vec4 field = texelFetch(fields, texel, 0);
	bool is_ripe = cover == RIPE_CROP;
	bool is_grass = cover == UNFARMED;
	bool grows = is_ripe || cover == YOUNG_CROP || is_grass && field.a < 0.5;
	vec4 random = random_of(cell);
	float away = distance(CAMERA_POSITION_WORLD, vec3(root.x, ground_height(root), root.y));
	vec2 thinning = is_grass ? grass_thinning_metres : thinning_metres;
	vec2 sinking = is_grass ? grass_sinking_metres : sinking_metres;
	float thinned = smoothstep(thinning.x, thinning.y, away);
	float standing = 1.0 - smoothstep(sinking.x, sinking.y, away);
	// From above, the dark lower parts would show as lines.
	contrast = standing * (1.0 - 0.75 * smoothstep(0.8, 1.0, INV_VIEW_MATRIX[2].y));

	float size = UV2.y > 0.5 ? 1.0 : 1.0 - thinned;
	float tall = (is_ripe ? RIPE_METRES : is_grass ? GRASS_METRES : YOUNG_METRES) * (0.85 + (is_grass ? 0.6 : 0.3) * random.x) * standing * size;
	float wide = WIDTH_PX * metres_per_pixel * (0.9 + 0.2 * random.y) * size * mix(1.0, THINNED_WIDTH, thinned);
	float angle = PI * (random.z + UV2.x * (0.4 + 0.2 * random.w));
	vec2 along = vec2(cos(angle), sin(angle));
	vec2 lean = vec2(-along.y, along.x) * (fract(random.w * 7.0 + 0.5 * UV2.x) - 0.5) * 0.4 * tall;
	vec2 jitter = (fract(random.xy * 13.0) - 0.5) * 0.6 * metres_per_pixel;
	vec2 at = root + jitter + along * UV.x * wide + lean * UV.y;
	VERTEX = vec3(at.x, ground_height(at) - 0.03 + UV.y * tall, at.y);
	// Plants that aren't there shrink to a point, which draws nothing.
	if (!grows || tall < 0.01) {
		VERTEX = vec3(root.x, -1000.0, root.y);
	}
	VERTEX = (inverse(MODEL_MATRIX) * vec4(VERTEX, 1.0)).xyz;

	float patches = textureLod(patch_noise, patch_place(root), 0.0).r;
	if (is_grass) {
		colour = grass_colour(grass_base, textureLod(patch_noise, broad_place(root), 0.0).r, patches);
	} else if (is_ripe) {
		colour = ripe_crop_colour(ripe_colour, field.g, patches);
	} else {
		colour = young_crop_colour(young_colour, field.g, patches);
	}
	float first_picture = float(pictures_per_kind) * (is_grass ? 2.0 : is_ripe ? 1.0 : 0.0);
	picture = first_picture + floor(fract(random.w * 31.0 + 0.37 * UV2.x) * float(pictures_per_kind));
	// Lit like the ground, so a field doesn't change with the way its plants are turned.
	NORMAL = vec3(0.0, 1.0, 0.0);
	UV = vec2(UV.x + 0.5, 1.0 - UV.y);
}

void fragment() {
	if (overlay_share(FRAGCOORD.xy) > 0.5) {
		discard;
	}
	vec2 plant = texture(pictures, vec3(UV, picture)).rg;
	ALBEDO = colour * mix(1.0, 2.0 * plant.r, contrast);
	NORMAL = normalize((VIEW_MATRIX * vec4(0.0, 1.0, 0.0, 0.0)).xyz);
	ROUGHNESS = 1.0;
	ALPHA = plant.g;
	ALPHA_SCISSOR_THRESHOLD = 0.4;
	ALPHA_ANTIALIASING_EDGE = 0.3;
	ALPHA_TEXTURE_COORDINATE = UV * vec2(textureSize(pictures, 0).xy);
}
