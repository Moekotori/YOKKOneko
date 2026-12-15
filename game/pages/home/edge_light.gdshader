shader_type canvas_item;
render_mode unshaded;

// Only darken the lower corners. Preserve the tabletop between the controls.
void fragment() {
	float left = 1.0 - smoothstep(0.28, 0.49, UV.x);
	float right = smoothstep(0.63, 0.83, UV.x);
	float a = smoothstep(0.0, 0.85, UV.y) * (left + right);
	COLOR = vec4(0.014, 0.073, 0.20, a * 0.86 * COLOR.a);
}
