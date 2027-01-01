// The colour of standing crops, the same for the plants and for the ground under them.

// field_shade sets fields apart. patches is the repeating noise "patch_noise", read at patch_place.
vec3 young_crop_colour(vec3 colour, float field_shade, float patches) {
	colour *= 0.92 + 0.16 * field_shade;
	return mix(colour, colour * vec3(1.22, 1.02, 0.9), smoothstep(0.5, 0.85, patches));
}

vec3 ripe_crop_colour(vec3 colour, float field_shade, float patches) {
	return colour * (0.92 + 0.16 * field_shade) * (0.88 + 0.24 * patches);
}

vec2 patch_place(vec2 metres) {
	return metres / 460.0 + 0.37;
}
