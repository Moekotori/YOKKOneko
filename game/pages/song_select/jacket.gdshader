shader_type canvas_item;
render_mode unshaded;

#include "landscape.gdshaderinc"

uniform float focused : hint_range(0, 1) = 0.0;
uniform float hover : hint_range(0, 1) = 0.0;
uniform float shine : hint_range(-1, 2) = -1.0;
uniform vec2 rect_size = vec2(798.0, 112.0);
uniform float inset = 36.0;
uniform bool expanded = false;
uniform bool missing = false;
uniform vec4 sleeve : source_color = vec4(0.7, 0.75, 0.92, 1.0);
uniform vec4 accent : source_color = vec4(1.0, 0.51, 0.67, 1.0);
varying vec4 tint;

void vertex() {
	tint = COLOR;
}

void fragment() {
	vec2 p = UV * rect_size;
	// Pull out the jacket, keeping the type and the right edge stationary.
	vec2 local = p - vec2(inset, 0.0);
	vec2 half_size = (rect_size - vec2(inset, 0.0)) * 0.5;
	float radius = expanded && UV.y > 0.5 ? 0.0 : 16.0;
	vec2 d = abs(local - half_size) - half_size + radius;
	float dist = length(max(d, vec2(0.0))) + min(max(d.x, d.y), 0.0) - radius;
	float aa = max(fwidth(p.x) * 0.6, 0.35);
	float mask = 1.0 - smoothstep(-2.0 * aa, 0.0, dist);

	float cut = p.x - 180.0 + (p.y - half_size.y) * 0.32;
	vec3 paper = mix(vec3(0.135, 0.15, 0.255), vec3(0.076, 0.085, 0.16), UV.y);
	// Echo the artwork through the dark end of the sleeve. Keep the title area quiet.
	if (!missing && focused < 1.0 && UV.x > 0.28) {
		vec2 span = vec2(rect_size.x - 180.0, rect_size.y) * TEXTURE_PIXEL_SIZE;
		vec2 uv = (vec2((p.x - 180.0) / (rect_size.x - 180.0), UV.y) - 0.5) * span / max(span.x, span.y);
		vec4 art = texture(TEXTURE, 0.5 + uv);
		float wash = smoothstep(0.28, 0.94, UV.x) * (0.22 + hover * 0.08);
		paper = mix(paper, art.rgb, art.a * wash);
	}
	vec3 pearl = mix(vec3(1.0, 0.995, 1.0), vec3(1.0, 0.90, 0.944), smoothstep(0.40, 1.0, UV.x));
	vec3 surface = mix(paper + vec3(0.052, 0.042, 0.068) * hover, pearl, focused);
	if (cut < 10.0) {
		// Aspect-fill even for square album art and narrow stable thumbnails.
		vec2 box = vec2(180.0 + half_size.y * 0.32 - inset, rect_size.y);
		vec2 span = box * TEXTURE_PIXEL_SIZE;
		vec2 uv = (local / box - 0.5) * span / max(span.x, span.y);
		vec4 sample_color = texture(TEXTURE, 0.5 + uv / (1.0 + 0.045 * hover));
		vec3 picture = sample_color.rgb;
		if (missing && landscape.x >= 0.0) {
			picture = scenic_jacket(local / box, box.x / box.y);
		} else if (missing) {
			picture = mix(sleeve.rgb * 0.78, picture * sleeve.rgb, sample_color.a);
		} else {
			picture = mix(paper, picture, sample_color.a);
		}
		picture *= 0.90 + 0.10 * max(focused, hover);
		float seam = 1.0 - smoothstep(6.0 - aa, 6.0 + aa, cut);
		surface = mix(surface, mix(vec3(0.73, 0.77, 1.0), accent.rgb, focused), seam * (0.14 + 0.86 * focused));
		surface = mix(picture, surface, smoothstep(-aa, aa, cut));
	}
	float glint = 1.0 - smoothstep(0.0, 0.09, abs(UV.x + 0.045 * UV.y - shine));
	surface += vec3(0.14, 0.12, 0.13) * glint;
	float rim = smoothstep(-1.2 - aa, -1.2 + aa, dist);
	surface = mix(surface, vec3(0.88, 0.9, 1.0), rim * (0.13 + 0.27 * hover) * (1.0 - focused));
	COLOR = vec4(surface, mask * mix(0.965, 1.0, focused)) * tint;
}
