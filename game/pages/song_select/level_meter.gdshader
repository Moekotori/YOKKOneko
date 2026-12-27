shader_type canvas_item;
render_mode unshaded;

uniform vec4 tone : source_color = vec4(1.0);
uniform float level = 0.0;
uniform float fill : hint_range(0.0, 1.0) = 1.0;

void fragment() {
	vec2 p = (UV - 0.5) * vec2(128.0, 24.0);
	float x = p.x + p.y * 0.27 + 60.0;
	float index = clamp(floor(x / 12.0), 0.0, 9.0);
	float local = x - index * 12.0;
	vec2 d = abs(vec2(local - 6.0, p.y)) - vec2(4.0, 6.5) + 1.5;
	float edge = length(max(d, vec2(0.0))) + min(max(d.x, d.y), 0.0) - 1.5;
	float aa = max(fwidth(x) * 0.5, 0.25);
	float mask = 1.0 - smoothstep(-aa, aa, edge);
	// Fill the last segment proportionally, including ratings below one star.
	float amount = clamp(level - index, 0.0, 1.0);
	float lit = 1.0 - smoothstep(-aa, aa, local - mix(2.0, 10.0, amount));
	if (amount == 0.0 || amount == 1.0) {
		lit = amount;
	}
	vec4 ink = mix(vec4(0.84, 0.83, 1.0, 0.15), tone, lit);
	ink.a *= mask * clamp(fill * 12.0 - index, 0.0, 1.0);
	COLOR *= ink;
}
