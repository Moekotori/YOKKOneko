shader_type canvas_item;
render_mode unshaded, blend_disabled;

// Sample the reduced, already cropped viewport. Pair adjacent Gaussian weights
// in each linear lookup, covering every texel in a 13x13 kernel (sigma = 2).
uniform sampler2D crop : hint_screen_texture, filter_linear, repeat_disable;
const float TAP[7] = float[7](-5.20181, -3.29421, -1.40733, 0.0, 1.40733, 3.29421, 5.20181);
const float BELL[7] = float[7](0.010991, 0.091848, 0.297323, 0.199676, 0.297323, 0.091848, 0.010991);

void fragment() {
	vec3 soft = vec3(0.0);
	for (int y = 0; y < 7; y++) {
		for (int x = 0; x < 7; x++) {
			vec2 tap = SCREEN_UV + vec2(TAP[x], TAP[y]) * SCREEN_PIXEL_SIZE;
			soft += texture(crop, tap).rgb * BELL[x] * BELL[y];
		}
	}
	float gray = dot(soft, vec3(0.213, 0.715, 0.072));
	COLOR = vec4(mix(vec3(gray), soft, 1.02), 1.0);
}
