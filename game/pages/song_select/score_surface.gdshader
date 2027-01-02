shader_type canvas_item;
render_mode unshaded;

uniform sampler2D portrait : source_color, filter_linear_mipmap;
uniform vec2 rect_size = vec2(624.0, 64.0);
uniform vec4 mint : source_color = vec4(0.46, 0.9, 0.84, 1.0);
uniform bool best = false;
uniform bool guest = false;
uniform float hover : hint_range(0.0, 1.0) = 0.0;

void fragment() {
	vec2 p = UV * rect_size;
	float aa = max(fwidth(p.x) * 0.55, 0.4);
	float inset = min(p.x, rect_size.x - p.x);
	float rule = smoothstep(rect_size.y - 1.0 - aa, rect_size.y - 1.0 + aa, p.y) * step(16.0, inset);
	float alpha = max(hover * 0.12, rule * 0.14);
	vec3 ink = vec3(1.0);
	if (best) {
		float stripe = 1.0 - smoothstep(3.0 - aa, 3.0 + aa, p.x);
		ink = mint.rgb;
		alpha = max(alpha + 0.068, stripe);
	}
	vec2 local = p - vec2(82.0, rect_size.y * 0.5);
	float radius = length(local);
	if (radius < 20.0 + aa) {
		vec4 art = texture(portrait, local / 40.0 + 0.5);
		vec3 face = guest ? vec3(0.21, 0.22, 0.25) : mix(vec3(0.9, 0.91, 0.96), art.rgb, art.a);
		float mask = 1.0 - smoothstep(20.0 - aa, 20.0 + aa, radius);
		ink = mix(ink, face, mask);
		alpha = mix(alpha, 1.0, mask);
	}
	COLOR *= vec4(ink, alpha);
}
