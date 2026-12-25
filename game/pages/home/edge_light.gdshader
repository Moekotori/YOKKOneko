shader_type canvas_item;
render_mode unshaded;

// Taper the sea-blue shadow under the spectrum into the toolbar.
void fragment() {
	float right = smoothstep(0.70, 0.84, UV.x);
	float a = mix(0.74 * UV.y * UV.y, smoothstep(0.0, 0.85, UV.y), right);
	COLOR = vec4(0.015, 0.079, 0.25, a * 0.87 * COLOR.a);
}
