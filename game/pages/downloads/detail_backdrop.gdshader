shader_type canvas_item;
render_mode unshaded;

// Reuse the first thumbnail in the search area. Keep the centre crop in proportion.
uniform vec2 extent = vec2(1920.0, 224.0);
varying vec4 tint;

void vertex() {
	tint = COLOR;
}

void fragment() {
	vec2 span = extent * TEXTURE_PIXEL_SIZE;
	vec2 uv = (UV - 0.5) * span / max(span.x, span.y) + vec2(0.5, 0.42);
	vec3 art = textureLod(TEXTURE, uv, 2.2).rgb;
	vec3 wash = mix(vec3(0.36, 0.13, 0.31), vec3(0.19, 0.16, 0.36), UV.x);
	float peak = smoothstep(0.08, 0.68, UV.x) * (1.0 - smoothstep(0.70, 0.98, UV.x));
	float gain = (0.14 + 0.12 * peak) * (1.0 - smoothstep(0.36, 1.03, UV.y));
	COLOR = vec4(mix(wash, art, 0.25 + 0.45 * peak), gain) * tint;
}
