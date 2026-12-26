shader_type canvas_item;
render_mode unshaded;

// Keep the middle of the wide artwork clear, shading the navigation and type.
void fragment() {
	float head = 1.0 - smoothstep(-0.13, 0.37, UV.y);
	float foot = smoothstep(0.26, 1.03, UV.y);
	float left = 1.0 - smoothstep(0.0, 0.6, UV.x);
	float amount = max(0.80 * head, foot * (0.76 + 0.19 * left));
	amount += 0.12 * left * (1.0 - amount);
	COLOR = vec4(vec3(0.071, 0.060, 0.086), amount * COLOR.a);
}
