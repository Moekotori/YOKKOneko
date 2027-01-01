shader_type canvas_item;
render_mode unshaded, blend_premul_alpha;

uniform float axis = 0.5;
uniform vec2 lane_width = vec2(1.0, 0.0);
varying vec4 tint;

void vertex() {
	tint = COLOR;
}

void fragment() {
	float width = min(1.0, lane_width.x + lane_width.y * UV.y);
	vec2 source = vec2(axis + (UV.x - axis) / width, UV.y);
	if (source.x < 0.0 || source.x > 1.0) {
		discard;
	}
	// Sample across the footprint at the narrow end to keep thin dividers visible.
	vec4 ink = texture(TEXTURE, source);
	if (width < 0.75) {
		vec2 step_uv = vec2(TEXTURE_PIXEL_SIZE.x / (3.0 * width), 0.0);
		ink = (ink + texture(TEXTURE, source - step_uv) + texture(TEXTURE, source + step_uv)) / 3.0;
	}
	COLOR = ink * vec4(tint.rgb * tint.a, tint.a);
}
