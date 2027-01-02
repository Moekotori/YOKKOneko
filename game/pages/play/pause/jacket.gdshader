shader_type canvas_item;
render_mode unshaded, blend_premul_alpha;

uniform sampler2D soft : filter_linear, repeat_disable;
uniform float arrival : hint_range(0.0, 1.0) = 0.0;
uniform float brightness = 1.0;
uniform vec4 haze;
uniform vec4 middle;
uniform vec4 shadow;
uniform vec4 ink;
uniform vec2 axis;
uniform float advice : hint_range(0.0, 1.0) = 0.0;
varying float opacity;

void vertex() {
	opacity = COLOR.a;
}

vec4 premul(vec4 c) {
	return vec4(c.rgb * c.a, c.a);
}

// Mirror ECHO's 104-degree Dusk veil for the left-hand actions, never the art.
vec4 dusk(vec2 p, float status) {
	float t = dot(vec2(1.0 - p.x, p.y), axis);
	vec4 wash = mix(premul(haze), premul(middle), clamp((t - 0.14) / 0.40, 0.0, 1.0));
	wash = mix(wash, premul(shadow), clamp((t - 0.54) / 0.42, 0.0, 1.0));
	float stage = smoothstep(0.19, 0.55, p.x) * (1.0 - smoothstep(0.42, 0.89, p.y));
	wash *= 1.0 - 0.38 * stage;
	float radial = length((p - vec2(1.0, 1.04)) / vec2(0.76, 0.86));
	float foot = 0.42 * max(1.0 - length((p - vec2(0.0, 1.04)) / vec2(0.76, 0.86)) / 0.95, 0.0);
	float credits = 0.74 * (1.0 - smoothstep(0.40, 0.82, radial));
	float shade = (1.0 - foot) * (1.0 - credits) * (1.0 - status);
	// Let a little original detail through at the centre of the illustration.
	float focus = 0.32 * (1.0 - smoothstep(0.04, 0.48, length(p - vec2(0.61, 0.40))));
	vec3 blurred = texture(soft, p).rgb;
	vec3 tinted = blurred * (1.0 - focus) * (1.0 - wash.a) + wash.rgb;
	return vec4(mix(ink.rgb, tinted, shade), 1.0 - focus * (1.0 - wash.a) * shade);
}

void fragment() {
	float top = length(vec2(1.0 - UV.x, UV.y * 1.28));
	float status = advice * 0.74 * (1.0 - smoothstep(0.34, 0.80, top));
	vec4 plate = dusk(UV, status);
	if (arrival < 1.0) {
		float warm = 1.0 - smoothstep(0.0, 0.98, length(UV - vec2(0.90, 0.02)));
		float cool = 1.0 - smoothstep(0.0, 0.88, length(UV - vec2(0.24, 1.0)));
		vec3 base = vec3(0.047, 0.063, 0.086) + vec3(0.16, 0.09, 0.14) * warm
			+ vec3(0.024, 0.074, 0.099) * cool;
		plate = mix(vec4(base, 1.0), plate, arrival);
	}
	// Scale both the premultiplied veil and the original art visible through it.
	plate.rgb *= brightness;
	plate.a = 1.0 - (1.0 - plate.a) * brightness;
	COLOR = plate * opacity;
}
