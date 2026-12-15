shader_type canvas_item;
render_mode unshaded;

// The milky edge keeps the title legible even over the glitter on the water.
void fragment() {
	float u = UV.x + 0.045 * UV.y;
	float strength = 1.0 - smoothstep(0.28, 0.56, u);
	strength *= 1.0 - 0.76 * smoothstep(0.72, 0.96, UV.y);
	vec3 paper = mix(vec3(0.94,0.99,1.0), vec3(1.0), UV.y);
	COLOR = vec4(paper, strength * (0.45 + 0.51 * smoothstep(0.24,0.72,UV.y)) * COLOR.a);
}
