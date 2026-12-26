shader_type canvas_item;
render_mode unshaded;
uniform float opacity : hint_range(0.0, 1.0) = 0.24;

// The card's mip chain supplies the soft wash behind the cover at no extra decode cost.
void fragment() {
	vec3 low = textureLod(TEXTURE, UV, 4.5).rgb;
	float fade = (1.0 - smoothstep(0.10, 0.84, UV.x)) * (1.0 - smoothstep(0.32, 0.98, UV.y));
	COLOR = vec4(low, fade * opacity * COLOR.a);
}
