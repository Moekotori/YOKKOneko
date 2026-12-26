shader_type canvas_item;
render_mode unshaded;

uniform float frame = 0.0;
uniform float activity : hint_range(0.0, 1.0) = 0.0;
uniform bool custom_background = false;
uniform vec2 extent = vec2(1520.0, 60.0);

vec3 tint(float band) {
	if (custom_background) {
		return mix(vec3(0.45, 0.94, 1.0), vec3(0.98, 0.96, 1.0), smoothstep(0.0, 0.85, band));
	}
	vec3 blue = mix(vec3(0.02, 0.76, 0.89), vec3(0.16, 0.34, 0.89), smoothstep(0.05, 0.46, band));
	return mix(blue, vec3(0.21, 0.13, 0.63), smoothstep(0.42, 0.83, band));
}

void fragment() {
	float width = max(1.0, extent.x - 80.0);
	float count = max(1.0, round(width / 11.5));
	float slot = (UV.x * extent.x - 44.0) * count / width;
	float band = (floor(slot) + 0.5) / count;
	float taper = smoothstep(0.0, 0.105, min(band, 1.0 - band));

	// Blend adjacent time samples on the playback clock, including after a seek.
	vec2 texel = TEXTURE_PIXEL_SIZE;
	vec2 at = vec2(mix(texel.x * 0.5, 1.0 - texel.x * 0.5, band), (frame + 0.5) * texel.y);
	float level = mix(texture(TEXTURE, at).r, texture(TEXTURE, at - vec2(0.0, texel.y)).r, 0.28);
	float energy = level * (0.58 + 0.42 * level);

	// Each capsule grows in both directions so the bars never share a hard baseline.
	float radius = 2.65;
	float half_span = (extent.y * 0.45 - radius) * energy * taper * mix(0.36, 1.0, activity);
	float x = (fract(slot) - 0.5) * width / count;
	float y = abs(UV.y - 0.5) * extent.y;
	float distance_to_edge = length(vec2(x, max(0.0, y - half_span))) - radius;
	float aa = max(0.4, fwidth(UV.y) * extent.y * 0.55);
	float shape = 1.0 - smoothstep(-aa, aa, distance_to_edge);
	float opacity = 0.93 * activity * smoothstep(0.02, 0.45, level);
	COLOR = vec4(tint(band), shape * taper * opacity * COLOR.a);
}
