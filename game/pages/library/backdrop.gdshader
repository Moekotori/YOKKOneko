shader_type canvas_item;
render_mode unshaded;

void fragment() {
	vec2 p = UV;
	vec3 sky = mix(vec3(0.13,0.15,0.20), vec3(0.35,0.39,0.52), p.y);
	float horizon = exp(-6.0 * (1.0 - p.y));
	vec3 light = mix(vec3(0.63,0.33,0.86),vec3(0.30,0.87,1.0),smoothstep(0.0,0.58,p.x));
	light = mix(light,vec3(0.18,0.40,0.76),smoothstep(0.70,1.0,p.x));
	COLOR = vec4(mix(sky,light,horizon) + 0.13 * horizon,1.);
}
