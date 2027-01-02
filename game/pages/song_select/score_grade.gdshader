shader_type canvas_item;
render_mode unshaded;

uniform sampler2D facets : filter_linear;
varying vec2 point;

void vertex() {
	// Use label coordinates so both letters of SS share the same reflection.
	point = VERTEX - vec2(26.0, 32.0);
}

void fragment() {
	float facet = texture(facets, point / vec2(56.0, 28.0) + 0.5).a;
	float diagonal = point.y + point.x * 0.46;
	float light = 1.0 - smoothstep(-11.0, 6.0, diagonal);
	float glint = 1.0 - smoothstep(0.0, 2.6, abs(diagonal - 2.0));
	vec3 base = COLOR.rgb * (0.78 + 0.3 * facet);
	COLOR.rgb = mix(base, vec3(1.0), clamp(0.52 * light + 0.55 * glint + 0.28 * facet, 0.0, 1.0));
}
