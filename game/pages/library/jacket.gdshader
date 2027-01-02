shader_type canvas_item;
render_mode unshaded;

varying vec4 tint;

void vertex() {
	tint = COLOR;
}

void fragment() {
	vec2 p = UV - 0.5;
	float r = length(p);
	float aa = max(fwidth(r), 0.0001);
	vec2 crop = TEXTURE_PIXEL_SIZE / max(TEXTURE_PIXEL_SIZE.x, TEXTURE_PIXEL_SIZE.y);
	vec4 art = texture(TEXTURE, 0.5 + p * crop);
	vec3 rim = mix(vec3(0.11,0.74,1.0), vec3(0.47,1.0,0.96), UV.y);
	art = mix(art, vec4(rim,1.), smoothstep(.484-aa,.484+aa,r));
	art.a *= 1. - smoothstep(.495-aa,.495+aa,r);
	COLOR = art * tint;
}
