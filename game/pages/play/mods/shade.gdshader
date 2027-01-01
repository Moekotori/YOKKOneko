shader_type canvas_item;
render_mode unshaded;

uniform sampler2D selection : hint_screen_texture, repeat_disable, filter_linear_mipmap;

void fragment() {
	vec3 scene = textureLod(selection, SCREEN_UV, 4.65).rgb;
	float edge = smoothstep(0.15, 0.72, length(SCREEN_UV - 0.5));
	COLOR = vec4(mix(vec3(0.036, 0.035, 0.084), scene, 0.37 - edge * 0.17), COLOR.a);
}
