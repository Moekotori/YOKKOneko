shader_type canvas_item;
render_mode unshaded;

uniform float focused : hint_range(0, 1) = 0.0;
uniform float hover : hint_range(0, 1) = 0.0;
uniform float shine : hint_range(-1, 2) = -1.0;
uniform vec2 rect_size = vec2(850.0, 112.0);
uniform vec4 accent : source_color = vec4(1.0, 0.51, 0.67, 1.0);
uniform bool custom_row = false;
uniform vec4 row_color : source_color = vec4(0.0);
uniform float corner = 22.0;
uniform bool missing = false;
varying vec4 tint;

void vertex() {
	tint = COLOR;
}

void fragment() {
	vec2 half_size = rect_size * 0.5;
	float radius = min(corner, half_size.y);
	vec2 d = abs((UV - 0.5) * rect_size) - half_size + vec2(radius);
	float dist = length(max(d, vec2(0.0))) + min(max(d.x, d.y), 0.0) - radius;
	float alpha = 1.0 - smoothstep(-1.0, 0.0, dist);
	float ratio = (rect_size.y * TEXTURE_PIXEL_SIZE.y) / (rect_size.x * TEXTURE_PIXEL_SIZE.x);
	vec2 uv = (UV - vec2(0.715, 0.5)) * vec2(1.21, 1.21 * ratio) / (1.0 + hover * 0.055) + vec2(0.5, 0.495);
	vec4 sampled = texture(TEXTURE, custom_row ? UV : clamp(uv, 0.001, 0.999));
	vec3 picture = sampled.rgb;
	vec3 paper = vec3(0.133, 0.145, 0.228);
	paper = mix(paper, accent.rgb * vec3(0.36, 0.34, 0.45), focused);
	paper = mix(paper, row_color.rgb, row_color.a);
	paper += 0.055 * (1.0 - UV.y) + hover * 0.058;
	paper += accent.rgb * (0.17 * focused * (1.0 - smoothstep(0.0, 0.21, UV.x)));
	if (missing) {
		picture = paper + vec3(0.15,0.16,0.24) * texture(TEXTURE, vec2(fract(UV.x * 1.65), UV.y * 0.64)).a;
	}
	float photo = smoothstep(0.16, 0.76, UV.x + (UV.y - 0.5) * 0.045);
	float image_weight = smoothstep(0.0, 0.22, uv.x) * (0.14 + photo * (0.62 + 0.20 * focused + 0.08 * hover));
	vec3 surface = mix(paper, picture, custom_row ? 0.68 : image_weight);
	surface += vec3(1.0, 0.86, 0.96) * 0.12 * (1.0 - smoothstep(0.0, 0.13, abs(UV.x + 0.04 * UV.y - shine)));
	float border = smoothstep(-2.8, -1.6, dist);
	surface = mix(surface, mix(vec3(0.78,0.80,0.94), accent.rgb, focused), border * max(0.065 + hover * 0.30, focused));
	COLOR = vec4(surface, alpha * 0.98) * tint;
}
