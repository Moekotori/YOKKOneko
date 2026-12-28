shader_type canvas_item;
render_mode unshaded;

uniform sampler2D backdrop : hint_screen_texture, repeat_disable, filter_linear_mipmap;

void fragment() {
	// Keep the diffusion radius proportional to the screen height.
	float lod = clamp(log2(1.0 / (70.0 * SCREEN_PIXEL_SIZE.y)), 2.0, 5.0);
	vec3 soft = textureLod(backdrop, SCREEN_UV, lod).rgb;
	// Subdue bright cuts before the skin adds its own column colours.
	vec3 ink = vec3(0.035, 0.048, 0.10);
	COLOR = vec4(mix(ink, soft, 0.55), COLOR.a);
}
