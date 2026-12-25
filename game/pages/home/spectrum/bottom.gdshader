shader_type canvas_item;
render_mode unshaded;

uniform float frame = 0.0;
uniform float activity : hint_range(0.0, 1.0) = 0.0;
uniform vec2 extent = vec2(1520.0, 128.0);

void fragment() {
	// Keep an odd number of bars so both halves share the lowest band.
	float half_count = max(1.0, floor(extent.x / 18.0));
	float pitch = extent.x / (half_count * 2.0 + 1.0);
	float slot = (UV.x - 0.5) * extent.x / pitch;
	float index = round(slot);
	float band = abs(index) / half_count;
	vec2 coord = vec2(mix(0.5 * TEXTURE_PIXEL_SIZE.x, 1.0 - 0.5 * TEXTURE_PIXEL_SIZE.x, band),
			(frame + 0.5) * TEXTURE_PIXEL_SIZE.y);
	float energy = texture(TEXTURE, coord).r;
	float fade = 1.0 - smoothstep(0.81, 1.0, band);
	float height = 3.0 + mix(19.0, 81.0, activity) * energy * (0.36 + 0.64 * energy) * fade;
	float x = (slot - index) * pitch;
	float y = (1.0 - UV.y) * extent.y;
	float aa = max(0.5, fwidth(y) * 0.65);
	float d = length(vec2(x, max(0.0, y - height))) - 2.35;
	float bar = 1.0 - smoothstep(-aa, aa, d);
	vec3 color = mix(vec3(0.27, 0.94, 1.0), vec3(0.61, 0.80, 1.0), band);
	float t = clamp(y / height, 0.0, 1.0);
	vec3 ink = mix(color, vec3(1.0), smoothstep(0.32, 1.0, t) * 0.92);
	float alpha = bar * (0.32 + 0.56 * t);
	COLOR = vec4(ink, alpha * fade * mix(0.72, 1.0, activity) * COLOR.a);
}
