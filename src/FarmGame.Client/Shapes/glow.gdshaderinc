#include "res://Shapes/srgb.gdshaderinc"

// How strongly lamps show at this time of day, from 0 to 1.
global uniform float lamp_light;

// The kinds are those of FarmGame.Client.Shapes.GlowKind; 0 doesn't glow.
const int WINDOW = 1;
const int LAMP = 2;
const int BEACON = 3;

const float GLOW_ENERGY = 1.6;
const float BEACON_SECONDS = 2.0;

// UV.x is the kind of glow, and UV.y and UV2 its colour. "lamps" and "beacons" are 1 where a machine's are on.
vec3 glow(vec2 uv, vec2 uv2, float lamps, float beacons) {
	int kind = int(uv.x + 0.5);
	float on = 0.0;
	if (kind == WINDOW) {
		on = 1.0;
	} else if (kind == LAMP) {
		on = lamps;
	} else if (kind == BEACON) {
		on = beacons * smoothstep(-0.6, 1.0, sin(TIME * TAU / BEACON_SECONDS));
	}
	return from_srgb(vec3(uv.y, uv2)) * (on * lamp_light * GLOW_ENERGY);
}
