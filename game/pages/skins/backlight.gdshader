shader_type canvas_item;
render_mode unshaded;
uniform sampler2D scene : hint_screen_texture, repeat_disable, filter_linear_mipmap;

void fragment() {
	vec3 art = textureLod(scene, SCREEN_UV, 4.6).rgb;
	vec3 shade = mix(vec3(0.035, 0.041, 0.06), art, 0.31);
	COLOR = vec4(shade, COLOR.a);
}
