shader_type canvas_item;
render_mode unshaded;

varying float y;
void vertex() {
    y = VERTEX.y;
}

void fragment() {
    vec3 coral = vec3(1., .51, .43);
    vec3 ice = vec3(.41, .91, 1.);
    COLOR.rgb *= mix(coral, ice, smoothstep(9., 62., y));
}
