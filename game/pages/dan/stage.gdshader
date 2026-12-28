shader_type canvas_item;
render_mode unshaded;

// Keep the centre of the jacket visible between the set list and the courses.
void fragment() {
	float x = UV.x + (UV.y - 0.5) * 0.13;
	float left = 1.0 - smoothstep(0.08, 0.56, x);
	float right = smoothstep(0.52, 0.90, x);
	float edge = smoothstep(0.18, 0.51, abs(UV.y - 0.5));
	float shade = max(max(left, right * 0.87), edge);
	vec3 ink = mix(vec3(0.062, 0.065, 0.158), vec3(0.105, 0.084, 0.194), left);
	COLOR = vec4(ink, mix(0.32, 0.91, shade) * COLOR.a);
}
