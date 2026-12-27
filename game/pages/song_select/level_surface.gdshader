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
	vec3 paper = mix(vec3(0.087, 0.098, 0.18), vec3(0.057, 0.065, 0.13), UV.x);
	float slant = p.x + (p.y - rect_size.y * 0.5) * 0.32;
	float light = 1.0 - smoothstep(0.0, 540.0, slant);
	vec3 ink = mix(paper, accent.rgb, (0.08 + 0.23 * light) * selected);
	ink += selected * vec3(0.045, 0.053, 0.080) + hover * 0.06;
	if (selected > 0.0) {
		float edge = min(p.y, rect_size.y - p.y);
		float line = 1.0 - smoothstep(1.2 - aa, 1.2 + aa, edge);
		float rail = 1.0 - smoothstep(5.0 - aa, 5.0 + aa, p.x);
		ink = mix(ink, accent.rgb, max(rail, line * (0.18 + 0.43 * light)) * selected);
	}
	if (!last) {
		float rule = smoothstep(rect_size.y - 1.0 - aa, rect_size.y - 1.0 + aa, p.y);
		ink += rule * 0.09 * step(28.0, min(p.x, rect_size.x - p.x));
	}
	COLOR *= vec4(ink, mask * 0.97);
}
