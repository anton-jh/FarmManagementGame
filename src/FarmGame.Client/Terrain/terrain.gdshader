shader_type spatial;
render_mode diffuse_burley, specular_disabled;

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
uniform vec4 layer_colours[COVERS] : source_color;
uniform vec3 layer_low : source_color;
uniform vec3 layer_high : source_color;
uniform vec2 height_range;

global uniform int map_layer;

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

	if (map_layer != 0) {
		// Mute the ground and lay crisp pixels over it, apart from each other when there is room.
		vec3 muted = vec3(dot(colour, vec3(0.3, 0.6, 0.1))) * 0.55;
		vec4 over;
		if (map_layer == 1) {
			over = layer_colours[cover_at(ivec2(floor(px)))];
		} else {
			float share = clamp((world.y - height_range.x) / (height_range.y - height_range.x), 0.0, 1.0);
			over = vec4(mix(layer_low, layer_high, floor(share * 12.0) / 11.0), 1.0);
		}
		vec2 width = fwidth(px);
		vec2 edge = min(fract(px), 1.0 - fract(px)) / width;
		float room = 1.0 - smoothstep(0.12, 0.3, max(width.x, width.y));
		float gap = map_layer == 1 ? (1.0 - smoothstep(0.3, 1.0, min(edge.x, edge.y))) * room : 0.0;
		float cover = over.a * (0.85 - 0.45 * gap);
		ALBEDO = mix(muted, over.rgb * 0.5, cover);
		EMISSION = over.rgb * 0.45 * cover;
	} else {
		ALBEDO = colour;
	}
	ROUGHNESS = 1.0;
}
