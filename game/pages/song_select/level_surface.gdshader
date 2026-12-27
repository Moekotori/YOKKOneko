shader_type canvas_item;
render_mode unshaded;

uniform vec4 accent : source_color = vec4(1.0);
uniform float selected : hint_range(0.0, 1.0) = 0.0;
uniform float hover : hint_range(0.0, 1.0) = 0.0;
uniform vec2 rect_size = vec2(798.0, 68.0);
uniform bool last = false;

void fragment() {
	vec2 p = UV * rect_size;
	float aa = max(fwidth(p.x) * 0.6, 0.35);
	// The song and its difficulties share one silhouette.
	float mask = 1.0;
	if (last) {
		vec2 corner = vec2(abs(p.x - rect_size.x * 0.5) - rect_size.x * 0.5, p.y - rect_size.y) + 16.0;
		mask -= smoothstep(16.0 - 2.0 * aa, 16.0, length(max(corner, vec2(0.0))));
	}
	vec3 paper = vec3(0.085, 0.091, 0.169);
	float light = 1.0 - smoothstep(0.0, 0.6, UV.x);
	vec3 ink = mix(paper, accent.rgb, (0.032 + 0.12 * light) * selected);
	ink += selected * vec3(0.051, 0.055, 0.084) + hover * 0.045;
	if (!last) {
		float rule = smoothstep(rect_size.y - 1.0 - aa, rect_size.y - 1.0 + aa, p.y);
		ink += rule * 0.09 * step(28.0, min(p.x, rect_size.x - p.x));
	}
	COLOR *= vec4(ink, mask * 0.97);
}
