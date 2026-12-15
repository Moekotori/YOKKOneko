shader_type canvas_item;
render_mode unshaded;
uniform sampler2D screen_texture : hint_screen_texture, repeat_disable, filter_linear_mipmap;
void fragment() {
    vec3 scene = textureLod(screen_texture, SCREEN_UV, 2.25).rgb;
    COLOR = vec4(mix(scene, vec3(0.018, 0.033, 0.093), 0.62), COLOR.a);
}
