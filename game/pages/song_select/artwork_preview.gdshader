shader_type canvas_item;
render_mode unshaded;

uniform vec2 extent;
varying vec4 tint;

void vertex() {
	tint = COLOR;
}

void fragment() {
	vec2 d = abs(UV - 0.5) * extent - extent * 0.5 + 11.0;
	float edge = length(max(d, 0.0)) - 11.0;
	float mask = 1.0 - smoothstep(-1.0, 0.0, edge);
	// Centre the illustration in the exposed right half, keeping the label legible.
	vec2 span = extent * TEXTURE_PIXEL_SIZE * vec2(0.64, 1.0);
	vec2 uv = (UV - vec2(0.68, 0.5)) * vec2(1.0 / 0.64, 1.0);
	vec4 art = texture(TEXTURE, 0.5 + uv * span / max(span.x, span.y));
	float wash = smoothstep(0.36, 0.84, UV.x + (UV.y - 0.5) * 0.06);
	vec3 ink = vec3(0.17, 0.18, 0.30);
	COLOR = vec4(mix(ink, art.rgb, art.a * wash * 0.92), mask) * tint;
}
