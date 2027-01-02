shader_type canvas_item;
render_mode unshaded;

// Use the original 310 x 90 artwork space for the wave and sparkles.
uniform vec2 compact_size = vec2(0.0);
varying vec2 point;
varying float paper_layer;

void vertex() {
	bool compact = compact_size.x > 0.0 && compact_size.y > 0.0;
	point = compact ? VERTEX * vec2(310.0, 90.0) / compact_size : VERTEX;
	paper_layer = 0.0;
	// The footer has a dark full-size backdrop, light letters and a dark arrow.
	if (compact) {
		if (VERTEX.x == 0.0 || VERTEX.x == compact_size.x) {
			paper_layer = 1.0;
		} else if (COLOR.r < 0.5) {
			float wave = TAU * TIME / 2.0;
			VERTEX.x += 1.5 * sin(wave);
			COLOR.a *= 0.86 + 0.14 * cos(wave);
		} else if (point.x < 210.0) {
			VERTEX.y += 1.6 * sin(TAU * (TIME / 4.0 - point.x / 185.0));
		}
	} else if (COLOR.r < 0.5) {
		VERTEX.y += 1.6 * sin(TAU * (TIME / 4.0 - point.x / 185.0));
	}
	// Only the two arrow quads have corners inside the middle of the pink tab.
	else if (point.x > 240.0 && point.y > 24.0 && point.y < 66.0) {
		float wave = TAU * (TIME / 2.0 - (point.x - UV.x * 26.0) / 82.0);
		VERTEX.x += 1.5 * sin(wave);
		COLOR.a *= 0.86 + 0.14 * cos(wave);
	} else {
		paper_layer = 1.0;
	}
}

float sparkle(vec2 p, float radius) {
	vec2 d = abs(p);
	return 1.0 - smoothstep(radius - 0.8, radius + 0.8, d.x + d.y + 0.85 * d.x * d.y);
}

vec3 footer_glow(vec3 base, float blush, float flash) {
	float fade = 1.0 - smoothstep(0.0, 148.0, distance(point, vec2(162.0, 45.0)));
	vec3 tint = vec3(1.0, 0.49, 0.72);
	vec3 glow = mix(base, tint, 0.6 * fade * blush);
	float pink = sparkle(point - vec2(43.0, 18.0), 3.0 + 4.0 * flash) * flash;
	pink += sparkle(point - vec2(198.0, 70.0), 7.0 - 3.0 * flash) * (1.0 - flash);
	float white = sparkle(point - vec2(284.0, 18.0), 6.0 + 3.0 * flash);
	return mix(mix(glow, tint, pink), vec3(1.0), white * 0.84);
}

void fragment() {
	if (paper_layer > 0.5) {
		float phase = TIME / 4.0;
		float blush = 0.08 + 0.045 * cos(TAU * phase);
		float flash = 0.5 + 0.5 * sin(TAU * phase * 2.0);
		if (compact_size.x > 0.0) {
			COLOR.rgb = footer_glow(COLOR.rgb, blush, flash);
		} else {
			vec3 paper = mix(COLOR.rgb, vec3(1.0, 0.49, 0.72), blush);
			float pink = sparkle(point - vec2(61.0, 22.0), 3.0 + 4.0 * flash) * flash;
			pink += sparkle(point - vec2(207.0, 68.0), 6.0 - 3.0 * flash) * (1.0 - flash);
			paper = mix(paper, vec3(1.0, 0.48, 0.69), pink * 0.78);
			float white = sparkle(point - vec2(296.0, 17.0), 9.0 + 4.0 * flash);
			white += sparkle(point - vec2(241.0, 72.0), 10.0 - 4.0 * flash);
			COLOR.rgb = mix(paper, vec3(1.0), min(white, 1.0));
		}
	}
}
