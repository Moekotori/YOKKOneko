shader_type canvas_item;
render_mode unshaded;

instance uniform float cursor = 0.0;

varying vec4 tint;
void vertex() {
    tint = COLOR;
}

float height_at(float density) {
    return (0.93 - density * 2.08) * 66.;
}

void fragment() {
    vec2 p = UV * vec2(496., 66.);
    float h = height_at(texture(TEXTURE, vec2(UV.x, 0.5)).r);
    float d = (p.y - h) / max(1., length(vec2(dFdx(h), dFdy(h))));
    float line = 1. - smoothstep(0.6, 1.95, abs(d));
    float fill = smoothstep(-0.6, 0.6, d) * (1. - UV.y) * 0.55;
    float played = step(UV.x, cursor);
    vec3 red = mix(vec3(1., .52, .49), vec3(.92, .22, .25), UV.x);
    vec3 ink = mix(vec3(.50, .53, .61), red, played);
    float alpha = max(line * mix(.78, 1., played), fill * mix(.5, 1., played));
    float cursor_height = height_at(texture(TEXTURE, vec2(cursor, 0.5)).r);
    float pin = length(p - vec2(cursor * 496., cursor_height));
    float beam = (1. - smoothstep(.25, 1.2, abs(p.x - cursor * 496.))) * .66;
    float highlight = max(beam, 1. - smoothstep(2.5, 3.7, pin)) * step(.0001, cursor);
    COLOR = tint * vec4(mix(ink, vec3(1.), highlight), max(alpha, highlight));
}
