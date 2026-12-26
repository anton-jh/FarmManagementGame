// The overlay that is on: 0 for none, otherwise FarmGame.Client.Overlays.Overlay.
global uniform int overlay;
// The round window onto the real ground: its centre and radius in screen pixels. Radius 0 when it is closed.
global uniform vec3 lens;

// 1 where the overlay shows, 0 where the real ground does.
float overlay_share(vec2 screen) {
	if (overlay == 0) {
		return 0.0;
	}
	return lens.z > 0.0 ? smoothstep(lens.z - 1.0, lens.z + 1.0, distance(screen, lens.xy)) : 1.0;
}

// What everything that isn't the overlay's subject looks like under it.
vec3 muted(vec3 colour) {
	return vec3(0.02 + 0.55 * dot(colour, vec3(0.3, 0.6, 0.1)));
}
