shader_type canvas_item;
render_mode unshaded;

// Work in the score sheet's coordinates so ultrawide windows, safe areas
// and the optional next-song strip keep the focal point clear of text.
uniform vec4 sheet = vec4(0.0667, 0.0463, 0.8667, 0.9074);
uniform bool summary = true;
uniform bool detail = false;
uniform sampler2D soft : filter_linear, repeat_disable;
uniform float settle : hint_range(0.0, 1.0) = 1.0;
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
	if (detail && settle >= 1.0) {
		COLOR = vec4(detail_backdrop(UV), opacity);
	} else {
		vec2 p = (UV - sheet.xy) / sheet.zw;
		vec2 ratio = sheet.zw * TEXTURE_PIXEL_SIZE / SCREEN_PIXEL_SIZE;
		vec2 scale = ratio / max(ratio.x * 0.88, ratio.y * 1.35);
		vec2 uv = (p - vec2(0.235, 0.325)) * scale * mix(0.94, 1.0, settle) + 0.5;
		vec4 art = texture(TEXTURE, clamp(uv, vec2(0.0), vec2(1.0)));
		vec3 tint = texture(TEXTURE, vec2(0.4, 0.33)).rgb + texture(TEXTURE, vec2(0.63, 0.57)).rgb;
		vec3 dusk = mix(vec3(0.063, 0.072, 0.104) + tint * 0.075, vec3(0.033, 0.040, 0.064), UV.y);
		float side = smoothstep(-0.2, -0.075, p.x) * (1.0 - smoothstep(0.24, 0.555, p.x));
		float sky = smoothstep(-0.03, 0.23, p.y) * (1.0 - smoothstep(0.33, 0.69, p.y));
		float reveal = summary ? side * (0.14 + 0.84 * sky) : 0.0;
		reveal *= smoothstep(-0.34, -0.09, p.y) * (1.0 - smoothstep(0.72, 0.96, p.y));
		vec3 backdrop = mix(dusk, art.rgb, reveal * art.a);
		if (detail) {
			backdrop = detail_backdrop(UV);
		}
		if (settle < 1.0) {
			// Leave a little of the jacket visible behind the last pulse.
			float glow = 1.0 - smoothstep(0.0, 0.56, length((UV - 0.5) * vec2(1.45, 1.0)));
			vec3 shade = dusk * 0.58 + vec3(0.12, 0.035, 0.065) * glow;
			backdrop = mix(shade + art.rgb * reveal * 0.13, backdrop, settle);
		}
		COLOR = vec4(backdrop, opacity);
	}
}
