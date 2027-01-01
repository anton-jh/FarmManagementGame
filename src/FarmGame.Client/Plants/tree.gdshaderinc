// What the core and the leaves of trees share.
#include "res://Overlays/overlay.gdshaderinc"
#include "res://Shapes/srgb.gdshaderinc"

// Distances from the camera over which the leaves draw back into the crown.
uniform vec2 leaf_metres;

// 1 where the tree has its leaves, 0 where it is only its core. "camera" and "root" are places in the world.
float leafy_share(vec3 camera, vec3 root) {
	return 1.0 - smoothstep(leaf_metres.x, leaf_metres.y, distance(camera, root));
}
