shader_type canvas_item;
render_mode unshaded;

uniform vec4 ink : source_color = vec4(0.19, 0.83, 1., 1.);
uniform float phase = 0.0;

// Pressed disc with a transparent hub, a fine spiral and two opposing spectral highlights.
void fragment() {
	vec2 p = (UV - 0.5) * 2.04;
	float r = length(p);
	float edge = max(fwidth(r), 0.001);
	float a = atan(p.y, p.x + 0.00001) + phase;
	float beam = pow(abs(cos(a + 0.87)), 8.);
	float silver = pow(abs(cos(a - 0.68)), 5.);
	vec3 prism = .5 + .5 * cos(12. * a + 3. * r + vec3(0., 2.1, 4.2));
	vec3 metal = mix(vec3(.14,.17,.26), ink.rgb, .48 + .28 * sin(3.*a + 1.7*r));
	metal += beam * (.48 * prism + .26) + silver * vec3(.36,.4,.42);
	float grooves = sin(420. * r + a) * (1. - smoothstep(.005,.013,edge));
	metal += .043 * grooves + .025 * sin(48.*r);
	metal *= 1. - .18 * step(.971,r);
	metal = mix(metal, vec3(.90,.96,1.), smoothstep(.979,.989,r));
	metal = mix(metal, ink.rgb, smoothstep(.987,.996,r));
	if (r < .415) {
		metal = mix(vec3(.05,.065,.10), ink.rgb, .10 + .09 * sin(a * 2.));
		if (r < .265) metal = vec3(.39,.42,.49) + .42 * silver + .37 * prism * beam;
		if (r < .229) metal *= .4;
		if (abs(r-.15) < .01 || abs(r-.255) < .004 || abs(r-.39) < .003) metal += .45;
	}
	float alpha = smoothstep(.127-edge,.127+edge,r) * (1.-smoothstep(1.-edge,1.+edge,r));
	COLOR = vec4(metal,alpha);
}
