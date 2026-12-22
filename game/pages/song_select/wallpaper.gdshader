shader_type canvas_item;
render_mode unshaded;

uniform vec2 extent = vec2(1920.0, 1080.0);
uniform float anchor : hint_range(0.0, 1.0) = 0.5;
uniform float framing : hint_range(0.0, 1.0) = 0.0;
uniform float arrival : hint_range(0.0, 1.0) = 0.0;
varying vec4 modulation;
void vertex() {
	modulation = COLOR;
}

void fragment() {
	// Fill the song screen and fit the complete, uncropped illustration in artwork mode.
	vec2 scale = extent * TEXTURE_PIXEL_SIZE;
	float zoom = mix(max(scale.x, scale.y), min(scale.x, scale.y), framing);
	zoom *= 1.0 + 0.04 * arrival * (1.0 - framing);
	float focus = mix(anchor, 0.5, framing);
	vec2 uv = (UV - vec2(focus, 0.5)) * scale / max(zoom, 0.0001) + 0.5;
	vec4 art = texture(TEXTURE, clamp(uv, vec2(0.0001), vec2(0.9999)));
	vec3 ink = vec3(0.042, 0.046, 0.106);
	float crop = step(0.0, min(uv.x, uv.y)) * step(max(uv.x, uv.y), 1.0);
	if (anchor < 0.45) {
		crop *= mix(1.0 - smoothstep(0.84, 1.0, uv.x), 1.0, framing);
	}
	COLOR = vec4(mix(ink, art.rgb, crop * art.a), 1.0) * modulation;
}
