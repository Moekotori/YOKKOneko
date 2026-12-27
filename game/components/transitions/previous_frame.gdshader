shader_type canvas_item;
render_mode unshaded;

uniform float progress : hint_range(0.0, 1.0) = 0.0;
uniform float direction : hint_range(-1.0, 1.0) = 1.0;

void fragment() {
	// Reveal from the incoming side. Keep both corners inside the old frame
	// throughout the push. A dialog leaves the page underneath perfectly still.
	float travel = abs(direction);
	float t = mix(progress, smoothstep(0.0, 1.0, progress), 0.38 * travel);
	t += mix(0.42, 0.20, travel) * t * (1.0 - t);
	// Follow the slope of the home illustration. Only the seam blends text.
	float axis = 0.5 + direction * (0.90 * (0.5 - UV.x) + 0.10 * (0.5 - UV.y));
	float width = mix(1.0, 0.21, travel);
	float start = axis * (1.0 - width);
	float alpha = 1.0 - smoothstep(start, start + width, t);
	vec2 pivot = vec2(0.5 + 0.5 * direction, 0.5);
	vec2 uv = mix(UV, pivot, travel * 0.027 * t);
	COLOR = vec4(texture(TEXTURE, uv).rgb, alpha);
}
