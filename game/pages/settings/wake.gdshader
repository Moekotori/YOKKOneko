shader_type canvas_item;
render_mode unshaded;

// Short coloured edges between the moving panel and the stage.
uniform float reach : hint_range(0.0, 1.0) = 0.0;

void fragment() {
	float t = UV.y;
	float arc = 1.0 - (t - 0.45) * (t - 0.45) * 3.1;
	float outer = (0.18 + 0.65 * arc + 0.14 * t) * reach;
	float inner = (0.71 - 0.63 * t * t) * reach;
	float aa = max(fwidth(UV.x), 0.001);
	vec3 ink = mix(vec3(0.99,0.24,0.51), vec3(0.18,0.85,0.97), smoothstep(inner - aa, inner + aa, UV.x));
	COLOR = vec4(ink, (1.0 - smoothstep(outer - aa,outer + aa, UV.x)) * smoothstep(0.0, 0.16, reach));
}
