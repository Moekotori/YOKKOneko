shader_type canvas_item;
render_mode unshaded;

uniform sampler2D portrait : source_color, filter_linear_mipmap;
uniform sampler2D facets : filter_linear;
uniform vec4 grade : source_color = vec4(1.0);
uniform vec2 rect_size = vec2(624.0, 62.0);
uniform bool best = false;
uniform float hover : hint_range(0.0, 1.0) = 0.0;

float rounded(vec2 p, vec2 half_size, float radius, float aa) {
	vec2 d = abs(p) - half_size + radius;
	float edge = length(max(d, vec2(0.0))) + min(max(d.x, d.y), 0.0) - radius;
	return 1.0 - smoothstep(-aa, aa, edge);
}

void fragment() {
	// Shear the masks only. Portrait, lettering and score columns stay upright.
	vec2 p = UV * rect_size;
	float h = rect_size.y * 0.5;
	float tilt = (p.y - h) * 0.20;
	float x = p.x + tilt;
	float aa = max(fwidth(x) * 0.55, 0.4);
	float edge = rect_size.x - 6.5;
	float end = edge - 48.0;
	float mask = rounded(vec2(x - rect_size.x * 0.5, p.y - h), vec2(edge - rect_size.x * 0.5, h), 10.0, aa);
	vec3 mint = mix(vec3(0.46, 1.0, 0.84), vec3(0.29, 0.76, 0.65), smoothstep(6.5, 74.0, x));
	vec3 rank = best ? mint : vec3(0.19, 0.20, 0.31);
	float inner = rounded(vec2(x - (end + 58.0) * 0.5, p.y - h), vec2((end - 58.0) * 0.5, h), 10.0, aa);
	float wash = smoothstep(end - 170.0, end + 12.0, x);
	vec3 body = mix(vec3(0.087, 0.094, 0.17), grade.rgb, 0.33 * wash);
	float tiles = texture(facets, vec2((rect_size.x - p.x) / 230.0, UV.y * 0.65)).a;
	vec3 ink = mix(rank, grade.rgb * (1.0 - 0.21 * tiles), step(end - 20.0, x));
	ink = mix(ink, body + 0.085 * tiles * wash, inner);
	float avatar = rounded(vec2(x - 89.0, p.y - h), vec2(h), 10.0, aa);
	vec4 art = texture(portrait, (p - vec2(89.0, h)) / 72.0 + 0.5);
	ink = mix(ink, mix(vec3(0.85, 0.88, 1.0), art.rgb, art.a), avatar);
	ink = mix(ink, vec3(1.0), hover * 0.13);
	COLOR *= vec4(ink, mask * mix(0.94, 1.0, max(avatar, hover)));
}
