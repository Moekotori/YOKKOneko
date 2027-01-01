shader_type canvas_item;
render_mode unshaded;

uniform float dim : hint_range(0, 1) = 0.18;
void fragment() {
	vec2 uv = UV;
	float left = (1.0 - smoothstep(0.05, 0.49, uv.x)) * (1.0 - smoothstep(0.39, 0.98, uv.y) * 0.72);
	float right = smoothstep(0.48, 0.98, uv.x);
	float edge = max(1.0 - smoothstep(0.0, 0.36, uv.y), smoothstep(0.70, 1.04, uv.y));
	float mask = 1.0 - (1.0 - left * 0.72) * (1.0 - right * 0.61) * (1.0 - edge * 0.70);
	vec3 tint = mix(vec3(0.027, 0.030, 0.092), vec3(0.049, 0.052, 0.134), uv.x);
	COLOR = vec4(tint, mix(dim, 0.96, mask) * COLOR.a);
}
