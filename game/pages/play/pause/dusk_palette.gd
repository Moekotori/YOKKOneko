extends RefCounted
## ECHO's Dusk palette, measured once from the whole cover before it is cropped.

const BINS := 24
const BASE := Color("0c1016")
var tone := Color("2a2e3a")
var ink := Color("06080d")
var dim := 0.5

func _init(sample: Image = null) -> void:
	if not sample:
		return
	var hues := PackedVector4Array()
	hues.resize(BINS)
	var light := PackedFloat32Array()
	var total := 0.0
	var mean := Vector4.ZERO
	for y in sample.get_height():
		for x in sample.get_width():
			var c := sample.get_pixel(x, y)
			if c.a < 0.08:
				continue
			var luminance := c.srgb_to_linear().get_luminance()
			total += luminance
			light.append(luminance)
			var rgb := Vector4(c.r, c.g, c.b, 1.0) * c.a
			mean += rgb
			var l := c.v * (1.0 - 0.5 * c.s)
			if l < 0.10 or l > 0.92:
				continue
			var s := (c.v - l) / minf(l, 1.0 - l)
			if s >= 0.12:
				var weight := (0.35 + s * 1.9) * (1.0 - absf(l - 0.55) * 1.4)
				hues[int(c.h * BINS) % BINS] += rgb * weight
	if light.is_empty():
		return
	light.sort()
	var p90 := light[ceili((light.size() - 1) * 0.90)]
	var exposure := pow(0.6 * total / light.size() + 0.4 * p90, 1.0 / 2.2)
	dim = clampf((1.0 - 0.27 / maxf(exposure, 0.01)) / 0.8, 0.30, 0.82)
	var dominant := mean
	var strongest := 0.0
	for i in BINS:
		var adjacent := hues[(i + 1) % BINS] + hues[(i + BINS - 1) % BINS]
		var strength := hues[i].w + 0.64 * adjacent.w
		if strength > strongest:
			strongest = strength
			dominant = hues[i] + adjacent
	var primary := Color(dominant.x, dominant.y, dominant.z) / dominant.w
	var value := primary.v
	var level := value * (1.0 - 0.5 * primary.s)
	var saturation := (value - level) / maxf(0.0001, minf(level, 1.0 - level))
	tone = _shade(primary.h, minf(saturation, 0.50) * 0.80, 0.20)
	ink = _shade(primary.h, minf(saturation, 0.55) * 0.70, 0.065)

static func _shade(hue: float, saturation: float, lightness: float) -> Color:
	# Both Dusk tones have HSL lightness below 0.5.
	return Color.from_hsv(hue, 2.0 * saturation / (1.0 + saturation), lightness * (1.0 + saturation))

func apply(shader: ShaderMaterial) -> void:
	var mix := Gradient.new()
	mix.interpolation_color_space = Gradient.GRADIENT_COLOR_SPACE_OKLAB
	mix.colors = PackedColorArray([BASE, tone])
	shader.set_shader_parameter("haze", Color(mix.sample(0.72), 0.02 + 0.67 * dim))
	mix.set_color(0, ink)
	shader.set_shader_parameter("middle", Color(mix.sample(0.52), 0.19 + 0.73 * dim))
	shader.set_shader_parameter("shadow", Color(mix.sample(0.30), 0.79 + 0.18 * dim))
	shader.set_shader_parameter("ink", ink)
