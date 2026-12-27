shader_type canvas_item;
render_mode unshaded;

// The title reads over a dark extension of the same image. The part in focus
// fills the right edge, even for the very wide covers supplied by osu!.
uniform vec2 extent = vec2(540.0, 180.0);
uniform float footer = 42.0;
uniform float hover : hint_range(0.0, 1.0) = 0.0;
uniform bool fit_banner = false;
varying vec4 tint;

void vertex() {
	tint = COLOR;
}

vec2 crop(vec2 point, vec2 box, vec2 pixel, float zoom) {
	vec2 span = box * pixel;
	return point * pixel / max(span.x, span.y) / zoom + 0.5;
}

void fragment() {
	vec2 p = UV * extent;
	vec2 d = abs(p - 0.5 * extent) - 0.5 * extent + 12.0;
	float edge = length(max(d, vec2(0.0))) + min(max(d.x, d.y), 0.0) - 12.0;
	float height = max(1.0, extent.y - footer);
	vec2 paper = vec2(extent.x, height);
	vec2 uv = crop(p - paper * 0.5, paper, TEXTURE_PIXEL_SIZE, 1.0);
	vec3 ambient = textureLod(TEXTURE, uv, 3.25).rgb;
	vec3 ink = vec3(0.111, 0.108, 0.16) + vec3(0.023, 0.015, 0.024) * hover;
	vec3 base = mix(ink, ambient, 0.105 + 0.025 * hover);

	// Keep the full width of a pack banner. It often contains the pack name.
	float aspect = TEXTURE_PIXEL_SIZE.y / TEXTURE_PIXEL_SIZE.x;
	bool banner = fit_banner && aspect > 1.75;
	vec2 box = vec2(extent.x * (banner ? 0.44 : 0.49), height);
	vec2 q = p - vec2(extent.x - box.x * 0.5, height * 0.5);
	vec2 coords = crop(q, box, TEXTURE_PIXEL_SIZE, 1.0 + hover * 0.045);
	float x = UV.x + 0.026 * (0.5 - p.y / height);
	float focus = mix(0.26 * smoothstep(0.31, 0.64, x), 1.0, smoothstep(0.585, 0.795, x));
	if (banner) {
		vec2 banner_size = vec2(box.x, box.x / aspect);
		coords = q / banner_size + 0.5;
		float frame = smoothstep(0.495, 0.505, abs(coords.y - 0.5));
		focus = smoothstep(0.55, 0.585, UV.x) * (1.0 - frame);
		base = mix(base, ambient, 0.19 * smoothstep(0.55, 0.78, UV.x));
	}
	// Don't stretch a column of edge pixels across the reading surface.
	if (!banner) {
		focus *= smoothstep(0.0, 0.085, coords.x);
	}
	vec3 photo = texture(TEXTURE, coords).rgb;
	float bottom = smoothstep(0.45, 1.0, p.y / height);
	vec3 color = mix(base, photo, focus * (1.0 - 0.24 * bottom - hover * 0.085));
	if (p.y >= height) {
		color = mix(vec3(0.126, 0.123, 0.18), ambient, 0.046) + vec3(0.035 * hover);
	}
	COLOR = vec4(color, 1.0 - smoothstep(-0.8, 0.0, edge)) * tint;
}
