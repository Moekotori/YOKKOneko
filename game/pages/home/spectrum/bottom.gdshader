shader_type canvas_item;
render_mode unshaded, blend_premul_alpha;

uniform vec2 extent = vec2(1920.0, 154.0);
uniform float tool_edge = 0.87;
uniform float gain_db = 0.0;

float reach(float band, float level) {
	return level * (0.94 + (0.42 + 0.4 * band) * (1.0 - level));
}

// Bars extend to the viewport edge. Only floating markers need a lower cut.
float sliver(vec2 p, float width, float height, float aa, bool is_marker) {
	float cut = min(height * 0.38, width * 0.62);
	float y = p.y - height * 0.5 - p.x * cut / width;
	float distance_y = (is_marker ? abs(y) : y) - (height - cut) * 0.5;
	return 1.0 - smoothstep(-aa, aa, max(abs(p.x) - width * 0.5, distance_y));
}

void fragment() {
	float span = max(1.0, extent.x * (tool_edge - 0.018));
	float u = UV.x * extent.x / span;
	float count = 1.0 / TEXTURE_PIXEL_SIZE.x;
	float step_x = span / count;
	float slot = u * count;
	float band = (floor(slot) + 0.5) / count;
	float gain = gain_db / 72.0;
	float level = max(0.0, texture(TEXTURE, vec2(band, 0.25)).r + gain);
	float peak = max(0.0, texture(TEXTURE, vec2(band, 0.75)).r + gain);
	float aa = max(0.45, fwidth(UV.y) * extent.y * 0.65);
	float fade = 1.0 - smoothstep(0.94, 1.0, u);
	float amplitude = (extent.y - 22.0) * COLOR.a * fade;
	vec2 p = vec2((fract(slot) - 0.5) * step_x, (1.0 - UV.y) * extent.y);
	float width = step_x * 0.66;
	float h = amplitude * reach(band, level);
	float marker = amplitude * reach(band, peak) + 4.0;
	float body = sliver(p, width, h, aa, false) * smoothstep(0.0, 0.04, level);
	float cap = sliver(p - vec2(0.0, marker), width, min(8.0, step_x * 0.4), aa, true)
		* smoothstep(0.02, 0.09, peak);

	vec3 blue = vec3(0.13, 0.85, 1.0);
	vec3 violet = vec3(0.48, 0.39, 1.0);
	vec3 pink = vec3(1.0, 0.32, 0.67);
	vec3 ink = mix(blue, violet, smoothstep(0.0, 0.52, u));
	ink = mix(ink, pink, smoothstep(0.51, 0.98, u));
	vec3 tips = mix(ink, vec3(0.96, 1.0, 1.0), smoothstep(0.40, 0.55, u));
	float energy = max(0.0, texture(TEXTURE, vec2(u, 0.25)).r + gain);
	float glow = 0.27 * energy * exp(-3.2 * (1.0 - UV.y));
	vec4 color = vec4(ink, 1.0) * glow;
	float falloff = smoothstep(0.0, 1.0, p.y / max(1.0, h));
	color = mix(color, vec4(ink, 1.0), body * (0.32 + 0.56 * falloff));
	color = mix(color, vec4(tips, 1.0), cap);
	COLOR = color * COLOR.a * fade;
}
