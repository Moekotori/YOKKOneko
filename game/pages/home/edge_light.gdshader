shader_type canvas_item;
render_mode unshaded;

// Contrast for user-supplied artwork only. The default stage has no footer.
void fragment() {
	float right = smoothstep(0.70, 0.84, UV.x);
	float a = mix(0.72 * UV.y * UV.y, smoothstep(0.0, 0.82, UV.y), right);
	COLOR = vec4(0.015, 0.079, 0.25, a * 0.83 * COLOR.a);
}
