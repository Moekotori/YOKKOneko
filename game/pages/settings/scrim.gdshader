shader_type canvas_item;
render_mode unshaded;

// Keep the home screen in place underneath the drawer. Lift the veil for size previews.
uniform float preview : hint_range(0.0, 1.0) = 0.0;

void fragment() {
	vec2 stage = (UV - vec2(0.69, 0.58)) * vec2(1.65, 1.0);
	float edge = smoothstep(0.04, 0.45, dot(stage, stage));
	float dim = mix(0.225, 0.36, edge);
	COLOR.a *= dim * (1.0 - preview * 0.85);
}
