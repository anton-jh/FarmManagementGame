// A height texture read smoothly (cubic B-spline from four linear reads), so contour lines have no corners.
// "grid" is in texels, with whole numbers at their centres.
float smooth_height(sampler2D heights, vec2 grid) {
	vec2 cell = floor(grid);
	vec2 f = grid - cell;
	vec2 f2 = f * f;
	vec2 f3 = f2 * f;
	vec2 w0 = (1.0 - 3.0 * f + 3.0 * f2 - f3) / 6.0;
	vec2 w1 = (4.0 - 6.0 * f2 + 3.0 * f3) / 6.0;
	vec2 w3 = f3 / 6.0;
	vec2 w2 = 1.0 - w0 - w1 - w3;
	vec2 g0 = w0 + w1;
	vec2 g1 = w2 + w3;
	vec2 size = vec2(textureSize(heights, 0));
	vec2 low = (cell - 0.5 + w1 / g0) / size;
	vec2 high = (cell + 1.5 + w3 / g1) / size;
	return g0.y * (g0.x * texture(heights, low).r + g1.x * texture(heights, vec2(high.x, low.y)).r)
		+ g1.y * (g0.x * texture(heights, vec2(low.x, high.y)).r + g1.x * texture(heights, high).r);
}

// How strongly a contour line covers this place: a thin line every step, a stronger one every fifth.
float contour_line(float height, float step_metres) {
	float steps = height / step_metres;
	float width = max(fwidth(steps), 1e-5);
	float line = abs(fract(steps + 0.5) - 0.5) / width;
	bool strong = abs(mod(floor(steps + 0.5) + 0.5, 5.0) - 0.5) < 0.1;
	float cover = strong ? 1.0 - smoothstep(0.7, 1.6, line) : 0.6 * (1.0 - smoothstep(0.3, 1.1, line));
	// Lines closer together than a few screen pixels would run into one patch.
	return cover * (1.0 - smoothstep(0.15, 0.4, width));
}
