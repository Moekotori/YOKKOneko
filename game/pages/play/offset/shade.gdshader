shader_type canvas_item;
render_mode unshaded;
uniform sampler2D screen_texture : hint_screen_texture, repeat_disable, filter_linear_mipmap;
void fragment() {
	vec3 scene = textureLod(screen_texture, SCREEN_UV, 2.45).rgb;
	COLOR = vec4(mix(scene, vec3(0.17, 0.28, 0.5), 0.47), COLOR.a);
}
