shader_type canvas_item;
render_mode unshaded;

void fragment() {
	vec2 span = vec2(502.0, 106.0) * TEXTURE_PIXEL_SIZE;
	vec2 uv = (UV - 0.5) * span / max(span.x, span.y) + 0.5;
	float x = UV.x + 0.05 * (UV.y - 0.5);
	float fade = smoothstep(0.0, 0.26, x) * (1.0 - smoothstep(0.63, 1.0, x));
	COLOR = vec4(texture(TEXTURE, uv).rgb, COLOR.a * fade * 0.48);
}
