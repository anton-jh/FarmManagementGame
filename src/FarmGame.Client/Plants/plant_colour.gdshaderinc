// The colour of crops and grass, the same for the plants and for the ground under them.

// field_shade sets fields apart. broad and patches are the repeating noise "patch_noise", read at broad_place and patch_place.
vec3 young_crop_colour(vec3 colour, float field_shade, float patches) {
	colour *= 0.92 + 0.16 * field_shade;
	return mix(colour, colour * vec3(1.22, 1.02, 0.9), smoothstep(0.5, 0.85, patches));
}

vec3 ripe_crop_colour(vec3 colour, float field_shade, float patches) {
	return colour * (0.92 + 0.16 * field_shade) * (0.88 + 0.24 * patches);
}

// Lusher and drier stretches.
vec3 grass_colour(vec3 colour, float broad, float patches) {
	return mix(colour * vec3(0.84, 0.93, 0.82), colour * vec3(1.2, 1.08, 1.02), smoothstep(0.25, 0.75, broad * 0.6 + patches * 0.4));
}

vec2 broad_place(vec2 metres) {
	return metres / 1900.0;
}

vec2 patch_place(vec2 metres) {
	return metres / 460.0 + 0.37;
}
