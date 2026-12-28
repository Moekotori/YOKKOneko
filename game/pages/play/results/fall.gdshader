shader_type canvas_item;
render_mode unshaded;

uniform float age : hint_range(0.0, 1.0);

void fragment() {
	// A single warm impact, strongest at the edges. Leave the last judgement
	// readable in the middle until the field recedes under the result.
	vec2 p = abs(2.0 * UV - 1.0);
	float edge = smoothstep(0.28, 1.32, length(p));
	float impact = 1.0 - smoothstep(0.025, 0.43, age);
	float veil = 1.0 - smoothstep(0.48, 1.0, age);
	vec3 wine = mix(vec3(0.075, 0.022, 0.055), vec3(0.95, 0.075, 0.20), impact);
	float alpha = mix(0.10 + 0.32 * edge, 0.17 + 0.42 * edge, impact);
	COLOR = vec4(wine, alpha * veil);
}
