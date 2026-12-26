shader_type canvas_item;
render_mode unshaded;

// Keep the centre of the original chart art clear. This scrim also covers
// bright overlays supplied by the player's skin.
void fragment() {
	vec2 p = UV;
	float edge = 1.0 - smoothstep(0.0, 0.61, p.x);
	float base = smoothstep(0.32, 0.85, p.y);
	float right = smoothstep(0.54, 1.04, p.x);
	float upper = 1.0 - smoothstep(0.0, 0.51, p.y);
	float info = (1.0 - smoothstep(0.27, 0.52, p.x)) * smoothstep(0.29, 0.54, p.y);
	float alpha = 0.10 + edge * (0.26 + 0.33 * base) + 0.42 * base + 0.16 * right + upper * 0.19 + info * 0.19;
	COLOR = vec4(0.045, 0.044, 0.12, min(0.95, alpha));
}
