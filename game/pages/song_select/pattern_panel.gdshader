shader_type canvas_item;
render_mode unshaded;

uniform vec2 rect_size = vec2(560.0, 46.0);
uniform float header_height = 46.0;
uniform bool hovered = false;
varying vec4 tint;

void vertex() {
	tint = COLOR;
}

void fragment() {
	vec2 p = UV * rect_size;
	vec2 d = abs(p - rect_size * 0.5) - rect_size * 0.5 + 17.0;
	float edge = length(max(d, vec2(0.0))) + min(max(d.x, d.y), 0.0) - 17.0;
	float mask = 1.0 - smoothstep(-1.0, 0.0, edge);

	// The folded strip and the open chart share one outline.
	vec3 rose = vec3(1.0, 0.52, 0.69);
	vec3 ice = vec3(0.54, 0.86, 1.0);
	vec3 base = vec3(0.058, 0.067, 0.155);
	vec2 centre = vec2(0.5, 0.5);
	float glow = max(0.0, 1.0 - length((UV - centre) * vec2(1.65, 1.8)));
	vec3 chart = base + vec3(0.085, 0.075, 0.20) * glow;
	chart += vec3(0.13, 0.035, 0.10) * max(0.0, 1.0 - UV.x - UV.y);
	chart += vec3(0.0, 0.07, 0.12) * max(0.0, UV.x + UV.y - 1.0);

	float slant = p.x + p.y * 0.36;
	float shine = max(0.0, 1.0 - slant / 330.0);
	vec3 strip = base + vec3(0.05, 0.055, 0.105) + vec3(0.25, 0.043, 0.092) * shine;
	float facets = texture(TEXTURE, p / vec2(224.0, 108.0)).a;
	strip += 0.07 * shine * facets + (hovered ? 0.06 : 0.0);
	strip += rose * 0.5 * (1.0 - smoothstep(1.0, 2.0, abs(slant - 64.0)));
	vec3 ribbon = rose + vec3(0.035, 0.18, 0.08) * (1.0 - p.y / header_height) + facets * 0.09;
	strip = mix(ribbon, strip, smoothstep(57.0, 58.0, slant));

	float title = 1.0 - smoothstep(header_height - 0.5, header_height + 0.5, p.y);
	vec3 surface = mix(chart, strip, title);
	vec3 rim = mix(rose, ice, UV.x);
	float border = smoothstep(-1.9, -1.0, edge);
	surface = mix(surface, rim, border * (hovered ? 0.73 : 0.32));
	COLOR = vec4(surface, mask * mix(0.935, 0.97, title)) * tint;
}
