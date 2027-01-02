// A small print for songs with no jacket. One seed per song, no per-song textures.
uniform vec4 landscape;

float print_noise(vec2 cell) {
	vec3 p = fract(cell.xyx * vec3(0.1031, 0.1030, 0.0973));
	p += dot(p, p.yzx + 33.33);
	return fract((p.x + p.y) * p.z);
}

vec3 scenic_jacket(vec2 uv, float aspect) {
	float scene = landscape.x;
	float phase = landscape.w * 6.283;
	vec3 ink = vec3(0.083, 0.076, 0.21);
	vec3 high = mix(vec3(0.14, 0.16, 0.52), vec3(0.56, 0.19, 0.52), landscape.y);
	vec3 low = mix(vec3(1.0, 0.45, 0.57), vec3(1.0, 0.82, 0.47), landscape.z);
	if (landscape.w < 0.38) {
		high = mix(vec3(0.08, 0.12, 0.36), vec3(0.06, 0.46, 0.69), landscape.z);
		low = mix(vec3(0.27, 0.93, 0.85), vec3(0.98, 0.73, 0.92), landscape.y);
	}
	vec3 light = vec3(1.0, 0.965, 0.82);
	vec3 sky = mix(high, low, smoothstep(-0.14, 0.71, uv.y));
	vec2 p = (uv - vec2(0.28 + 0.34 * landscape.z, 0.36 + 0.17 * landscape.y)) * vec2(aspect, 1.0);
	float radius = 0.16 + 0.12 * landscape.w;
	float d = length(p);
	sky += light * 0.19 * max(0.0, 1.0 - d * 2.2);

	vec2 grid = uv * vec2(aspect, 1.0) * 7.0 + phase;
	float star = print_noise(floor(grid));
	vec2 v = abs(fract(grid) - vec2(0.26 + star * 0.5, 0.75 - star * 0.5));
	float sparkle = min(length(v), min(v.x, v.y) * 2.5 + max(v.x, v.y) * 0.32);
	sky = mix(sky, light, (1.0 - smoothstep(0.01, 0.07, sparkle)) * step(0.72, star) * (1.0 - uv.y));

	float disc = 1.0 - smoothstep(radius - 0.007, radius + 0.007, d);
	if (scene == 1.0) {
		// A tilted ring crosses in front of the planet on the near side.
		vec2 orbit = vec2(p.x, p.y + p.x * 0.38);
		float ring = length(orbit * vec2(1.0, 4.6)) / radius;
		vec3 planet = mix(light, low, smoothstep(-radius, radius, orbit.y));
		sky = mix(sky, planet, disc);
		float band = 1.0 - smoothstep(0.08, 0.17, abs(ring - 1.52));
		sky = mix(sky, light, band * max(1.0 - disc, step(0.0, orbit.y)));
	} else {
		if (scene == 2.0 && p.y > 0.0) disc *= smoothstep(0.0, 0.23, fract(p.y * 20.0));
		sky = mix(sky, light, disc);
	}

	float x = uv.x * aspect;
	for (int i = 0; i < 3; i++) {
		float layer = float(i);
		float t = x * (4.0 + layer) + phase + layer * 2.7;
		float h = 0.59 + layer * 0.13;
		vec3 shade = mix(ink, high, 0.82 - layer * 0.35);
		if (scene == 2.0) {
			float column = floor(x * (18.0 - layer * 4.0) + phase);
			h += 0.12 - 0.32 * print_noise(vec2(column, layer + phase));
			vec2 window = vec2(x * 48.0, uv.y * 27.0);
			if (uv.y > h + 0.03 && print_noise(floor(window)) > 0.77)
				shade = mix(shade, low, step(0.53, fract(window.x)) * step(0.66, fract(window.y)));
		} else if (scene == 3.0) {
			h += sin(t * 1.6) * 0.06 + sin(t * 3.3) * 0.023;
			shade += low * 0.55 * (1.0 - smoothstep(0.008, 0.025, abs(h - uv.y)));
		} else {
			h += abs(fract(t * 0.23) - 0.5) * 0.37 - 0.10 + sin(t * 3.1) * 0.021;
		}
		sky = mix(sky, shade, smoothstep(h - 0.006, h + 0.006, uv.y));
	}
	return sky;
}
