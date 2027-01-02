shader_type canvas_item;
render_mode unshaded;

uniform sampler2D soft : filter_linear, repeat_disable;
uniform float settle : hint_range(0.0, 1.0) = 1.0;
uniform float approach : hint_range(0.0, 1.0) = 0.0;
varying float opacity;

void vertex() {
	opacity = COLOR.a;
}

vec3 detail_backdrop(vec2 uv) {
	vec3 art = texture(soft, uv).rgb;
	float light = dot(art, vec3(0.213, 0.715, 0.072));
	vec3 colour = mix(vec3(light), art, 0.78);
	// Shade the header and controls, leaving more colour along the side margins.
	vec2 edge = uv - 0.5;
	float vignette = 1.0 - 0.38 * smoothstep(0.22, 0.5, dot(edge, edge));
	float gain = 0.33 + 0.21 * smoothstep(0.09, 0.35, uv.y);
	gain *= 1.0 - 0.62 * smoothstep(0.64, 0.98, uv.y);
	gain *= 1.0 - 0.34 * smoothstep(0.4, 1.0, light);
	return vec3(0.044, 0.051, 0.066) + colour * gain * vignette;
}

void fragment() {
	vec2 crop = (UV - 0.5) * (1.0 - 0.045 * approach) + 0.5;
	vec3 backdrop = detail_backdrop(crop) * (1.0 - 0.58 * approach);
	if (settle < 1.0) {
		// Keep the failure pulse behind the same crop as the resting page.
		float glow = 1.0 - smoothstep(0.0, 0.56, length((UV - 0.5) * vec2(1.45, 1.0)));
		vec3 shade = vec3(0.04, 0.04, 0.06) + vec3(0.12, 0.035, 0.065) * glow;
		backdrop = mix(shade + backdrop * 0.13, backdrop, settle);
	}
	COLOR = vec4(backdrop, opacity);
}
