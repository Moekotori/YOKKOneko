shader_type canvas_item;
render_mode unshaded;

uniform vec2 extent = vec2(550.0, 120.0);
uniform float hover : hint_range(0.0, 1.0) = 0.0;
varying vec4 tint;

void vertex() {
	tint = COLOR;
}

void fragment() {
	// Center-crop the focal point in the left third and carry its colors under the title.
	vec2 pixels = extent * TEXTURE_PIXEL_SIZE;
	float zoom = max(0.39 * pixels.x, pixels.y) * (1.0 + 0.06 * hover);
	vec2 focal = (UV - vec2(0.168, 0.5)) * pixels / zoom + vec2(0.5);
	vec3 art = texture(TEXTURE, focal).rgb;
	vec3 wash = textureLod(TEXTURE, UV, 4.0).rgb;
	float edge = UV.x + (UV.y - 0.5) * 0.061;
	vec3 ink = mix(vec3(0.085, 0.092, 0.174), vec3(0.152, 0.11, 0.205), hover);
	ink = mix(ink, wash, 0.09 + 0.06 * hover + (1.0 - UV.y) * 0.045);
	float reveal = 1.0 - smoothstep(0.18 + hover * 0.01, 0.335, edge);
	vec3 face = mix(ink, art, reveal);
	vec2 d = abs(UV - 0.5) * extent - extent * 0.5 + 10.0;
	float distance_to_edge = length(max(d, vec2(0.0))) + min(max(d.x, d.y), 0.0) - 10.0;
	float mask = 1.0 - smoothstep(-1.0, 0.0, distance_to_edge);
	face = mix(face, vec3(1.0, 0.68, 0.81), smoothstep(-2.0, -0.85, distance_to_edge) * (0.10 + hover * 0.78));
	COLOR = vec4(face, mask) * tint;
}
