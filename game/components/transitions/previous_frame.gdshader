shader_type canvas_item;
render_mode unshaded;

uniform float progress : hint_range(0.0, 1.0) = 0.0;
uniform float direction : hint_range(-1.0, 1.0) = 1.0;
uniform bool in_place = false;

void fragment() {
	// Stagger opacity, never the sample position. Shared controls and lettering
	// stay registered even when the next turn captures a half-blended frame.
	float axis = 0.5 + direction * (0.5 - UV.x);
	float width = in_place ? 0.62 : mix(1.0, 0.48, abs(direction));
	float lead = in_place || direction == 0.0 ? 0.42 : 0.20;
	float t = progress + lead * progress * (1.0 - progress);
	float start = axis * (1.0 - width);
	float alpha = 1.0 - smoothstep(start, start + width, t);
	COLOR = vec4(texture(TEXTURE, UV).rgb, alpha);
}
