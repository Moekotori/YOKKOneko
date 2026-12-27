shader_type canvas_item;
render_mode unshaded;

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

	vec3 paper = mix(vec3(0.103, 0.108, 0.191), vec3(0.145, 0.152, 0.252), 1.0 - UV.y);
	vec3 pearl = mix(vec3(1.0, 0.986, 0.989), vec3(1.0, 0.864, 0.91), smoothstep(0.41, 1.0, UV.x));
	vec3 surface = mix(paper + 0.05 * hover, pearl, focused);
	float cut = p.x - 180.0 + (p.y - half_size.y) * 0.32;
	if (cut < 10.0) {
		// Aspect-fill even for square album art and narrow stable thumbnails.
		vec2 box = vec2(180.0 + half_size.y * 0.32 - inset, rect_size.y);
		vec2 span = box * TEXTURE_PIXEL_SIZE;
		vec2 uv = (local / box - 0.5) * span / max(span.x, span.y);
		vec4 sample_color = texture(TEXTURE, 0.5 + uv / (1.0 + 0.045 * hover));
		vec3 picture = sample_color.rgb;
		if (missing) {
			picture = mix(sleeve.rgb * 0.78, picture * sleeve.rgb, sample_color.a);
		} else {
			picture = mix(paper, picture, sample_color.a);
		}
		picture *= 0.85 + 0.15 * max(focused, hover);
		float seam = 1.0 - smoothstep(6.0 - aa, 6.0 + aa, cut);
		surface = mix(surface, accent.rgb, seam * focused);
		surface = mix(picture, surface, smoothstep(-aa, aa, cut));
	}
	float glint = 1.0 - smoothstep(0.0, 0.09, abs(UV.x + 0.045 * UV.y - shine));
	surface += vec3(0.14, 0.12, 0.13) * glint;
	float rim = smoothstep(-1.2 - aa, -1.2 + aa, dist);
	surface = mix(surface, vec3(0.88, 0.9, 1.0), rim * (0.12 + 0.19 * hover) * (1.0 - focused));
	COLOR = vec4(surface, mask * mix(0.965, 1.0, focused)) * tint;
}
