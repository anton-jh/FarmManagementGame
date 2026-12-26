shader_type spatial;
render_mode diffuse_burley, specular_disabled;

#include "res://Overlays/overlay.gdshaderinc"

const int YOUNG_CROP = 4;
const int RIPE_CROP = 5;

uniform sampler2D ground : filter_nearest, repeat_disable;
uniform sampler2D fields : filter_nearest, repeat_disable;
uniform sampler2D heights : filter_linear, repeat_disable;
uniform vec3 young_colour : source_color;
uniform vec3 ripe_colour : source_color;
// The tile's corner in metres, and the size of a map pixel.
uniform vec2 tile_corner;
uniform float metres_per_pixel;
uniform float height_spacing_px;

// 1 when the camera is close enough for standing crops, 0 when only the ground's colour shows them.
global uniform float crop_detail;

varying flat vec3 colour;

void vertex() {
	vec3 root = (MODEL_MATRIX * vec4(0.0, 0.0, 0.0, 1.0)).xyz;
	ivec2 texel = ivec2(floor((root.xz - tile_corner) / metres_per_pixel)) + 1;
	int cover = int(texelFetch(ground, texel, 0).r * 255.0 + 0.5);
	float tall = cover == RIPE_CROP ? 0.95 : (cover == YOUNG_CROP ? 0.4 : 0.0);
	tall *= crop_detail * (0.85 + 0.3 * fract(sin(dot(root.xz, vec2(12.9898, 78.233))) * 43758.5453));

	vec2 grid = root.xz / (metres_per_pixel * height_spacing_px);
	float y = texture(heights, (grid + 0.5) / vec2(textureSize(heights, 0))).r;
	vec3 at = (MODEL_MATRIX * vec4(VERTEX.x, 0.0, VERTEX.z, 1.0)).xyz;
	at.y = y - 0.05 + VERTEX.y * tall;
	// Plants that aren't there shrink to a point, which draws nothing.
	if (tall < 0.01) {
		at = vec3(root.x, y - 1.0, root.z);
	}
	VERTEX = (inverse(MODEL_MATRIX) * vec4(at, 1.0)).xyz;
	colour = (cover == RIPE_CROP ? ripe_colour : young_colour) * (0.94 + 0.12 * texelFetch(fields, texel, 0).g);
	NORMAL = normalize(mix(vec3(0.0, 1.0, 0.0), NORMAL, 0.35 * crop_detail));
}

void fragment() {
	if (overlay_share(FRAGCOORD.xy) > 0.5) {
		discard;
	}
	// On slivers thinner than a screen pixel the height can be read outside the triangle.
	ALBEDO = colour * mix(1.0, 0.72 + 0.36 * clamp(UV.y, 0.0, 1.0), crop_detail);
	ROUGHNESS = 1.0;
}
