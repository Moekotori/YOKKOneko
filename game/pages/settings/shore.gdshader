shader_type canvas_item;
render_mode unshaded;

// A narrow strip of the home sky, fading into the header at the type and search field.
void fragment() {
	vec2 sky = vec2(0.29, 0.377) + UV * vec2(0.511, 0.216);
	vec3 scene = texture(TEXTURE, sky).rgb;
	float mask = smoothstep(0.12, 0.74, UV.x) * (1.0 - smoothstep(0.48, 1.0, UV.y));
	COLOR = vec4(scene * vec3(0.7, 0.84, 1.0), COLOR.a * mask * 0.80);
}
