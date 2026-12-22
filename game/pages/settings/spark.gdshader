shader_type canvas_item;
render_mode unshaded;

// A two-beat sweep crosses the crest on the beat. No free-running shader clock.
uniform float cursor = -1.0;

void fragment() {
	float distance_to_pulse = abs(UV.x - cursor);
	float strength = (1.0 - smoothstep(0.01, 0.115, distance_to_pulse)) * smoothstep(0.6, 0.75, UV.y);
	COLOR.rgb = mix(COLOR.rgb, vec3(1.0, 0.99, 0.84), strength);
	COLOR.a = min(1.0, COLOR.a * (1.0 + strength * 0.45));
}
