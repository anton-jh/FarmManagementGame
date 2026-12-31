// Vertex colours are given in sRGB.
vec3 from_srgb(vec3 colour) {
	return mix(pow((colour + 0.055) / 1.055, vec3(2.4)), colour / 12.92, lessThan(colour, vec3(0.04045)));
}
