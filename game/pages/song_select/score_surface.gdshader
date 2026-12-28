shader_type canvas_item;
render_mode unshaded;

uniform sampler2D portrait : source_color, filter_linear_mipmap;
uniform sampler2D facets : filter_linear;
uniform vec4 grade : source_color = vec4(1.0);
uniform vec2 rect_size = vec2(624.0, 62.0);
uniform vec4 mint : source_color = vec4(0.47, 1.0, 0.83, 1.0);
uniform bool best = false;
uniform bool guest = false;
uniform float hover : hint_range(0.0, 1.0) = 0.0;

float rounded(vec2 p, vec2 half_size, float radius, float aa) {
	vec2 d = abs(p) - half_size + radius;
	float edge = length(max(d, vec2(0.0))) + min(max(d.x, d.y), 0.0) - radius;
	return 1.0 - smoothstep(-aa, aa, edge);
}

void fragment() {
	vec2 p = UV * rect_size;
	float h = rect_size.y * 0.5;
	vec2 half_size = rect_size * 0.5;
	vec2 local = p - half_size;
	float aa = max(fwidth(p.x) * 0.55, 0.4);
	float mask = rounded(local, half_size - 0.6, 12.0, aa);
	float rim = 1.0 - rounded(local, half_size - 1.9, 11.0, aa);
	float x = p.x + (p.y - h) * 0.32;
	vec3 ink = mix(vec3(0.11, 0.123, 0.218), vec3(0.058, 0.064, 0.132), UV.x);
	float rank = 1.0 - smoothstep(56.0 - aa, 56.0 + aa, x);
	if (best) {
		ink = mix(ink, mint.rgb, 0.16 * (1.0 - smoothstep(0.0, 370.0, x)));
		ink = mix(ink, mint.rgb, rank * (0.96 - 0.13 * UV.y));
	} else {
		ink += 0.05 * rank;
	}
	float tail = rect_size.x - x;
	if (tail < 145.0) {
		float grade_tab = 1.0 - smoothstep(58.0 - aa, 58.0 + aa, tail);
		float tiles = texture(facets, vec2((rect_size.x - p.x) / 230.0, UV.y * 0.65)).a;
		ink = mix(ink, grade.rgb, (0.12 + 0.08 * tiles) * grade_tab + 0.095 * (1.0 - smoothstep(0.0, 145.0, tail)));
	}
	ink += 0.072 * hover;
	ink = mix(ink, best ? mint.rgb : vec3(0.78, 0.84, 1.0), rim * ((best ? 0.54 : 0.08) + hover * 0.27));

	// Keep the portrait circular like the one in the navigation bar.
	vec2 centre = p - vec2(91.0, h);
	float avatar = 1.0 - smoothstep(23.0 - aa, 23.0 + aa, length(centre));
	if (abs(centre.x) < 26.0) {
		vec4 art = texture(portrait, centre / 46.0 + 0.5);
		float ring = 1.0 - smoothstep(24.5 - aa, 24.5 + aa, length(centre));
		ink = mix(ink, best ? mint.rgb : vec3(0.46, 0.50, 0.67), ring);
		vec3 face = guest ? mix(vec3(0.13, 0.16, 0.27), grade.rgb, 0.23 - 0.16 * UV.y)
			: mix(vec3(0.85, 0.88, 1.0), art.rgb, art.a);
		ink = mix(ink, face, avatar);
	}
	COLOR *= vec4(ink, mask * mix(best ? 0.98 : 0.92, 1.0, max(avatar, hover)));
}
