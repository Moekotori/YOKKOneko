shader_type canvas_item;
render_mode unshaded;

// Artwork remains untouched at its focal point. Darken only the typography and list areas.
uniform vec4 accent : source_color = vec4(1.0, 0.51, 0.67, 1.0);

uniform sampler2D cover : source_color, filter_linear_mipmap, repeat_disable;
uniform bool has_cover = false;

void fragment() {
	vec2 p = UV;
	float edge = p.x + p.y * 0.13;
	float shade = smoothstep(0.445, 0.638, edge);
	float base = smoothstep(0.36, 0.865, p.y);
	float left = 1.0 - smoothstep(-0.12, 0.17, p.x);
	float top = 1.0 - smoothstep(0.045, 0.25, p.y);
	float amount = max(max(shade, base), max(top * 0.55, left * 0.42));
	vec3 ink = mix(vec3(0.046, 0.052, 0.123), vec3(0.061, 0.066, 0.137), p.x);
	float flank = smoothstep(0.632, 0.634, edge);
	if (has_cover && flank > 0.0) {
		vec3 soft = textureLod(cover, vec2(1.0 - p.x, p.y), 5.0).rgb;
		ink = mix(ink, soft, 0.16 * flank * (1.0 - 0.75 * base));
	}
	float edge_light = 1.0 - smoothstep(0.0, 0.11, abs(edge - 0.633));
	float halo = max(0.0, 1.0 - distance((p - vec2(0.89, 0.49)) * vec2(1.7, 1.05), vec2(0.0)) * 1.85);
	ink += accent.rgb * (0.032 * flank + 0.061 * halo * halo + 0.034 * edge_light * flank);
	ink += vec3(0.13) * (1.0 - smoothstep(0.0, 0.0009, abs(edge - 0.633)));
	COLOR = vec4(ink, amount * COLOR.a);
}
