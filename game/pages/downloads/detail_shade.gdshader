shader_type canvas_item;
render_mode unshaded;

// The artwork comes in from the right, behind a continuous title and toolbar scrim.
void fragment() {
	float field = smoothstep(0.18, 0.64, UV.x);
	float head = 1.0 - smoothstep(0.025, 0.34, UV.y);
	float foot = smoothstep(0.48, mix(0.99, 0.94, field), UV.y);
	float edge = smoothstep(0.8, 1.0, UV.x);
	float ink = mix(1.0, 0.055 + 0.20 * edge, field);
	ink = mix(ink, 1.0, head * 0.90);
	ink = mix(ink, 1.0, foot);
	vec3 shade = mix(vec3(0.133, 0.098, 0.185), vec3(0.078, 0.075, 0.118), smoothstep(0.1, 0.98, UV.y));
	COLOR = vec4(shade, ink * COLOR.a);
}
