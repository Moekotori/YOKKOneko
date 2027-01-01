extends RefCounted
## Star rating colours shared by song select and the download browser.
## Colour stops from osu!lazer, osu.Game/Graphics/OsuColour.cs (ppy Pty Ltd, MIT).

const UNRATED := Color("aaaaaa")
const MSD_PER_STAR := 5.0
const DARK_BADGE := 6.50
const MIN_ACCENT_LUMINANCE := 0.32
const SPECTRUM := [
	[0.10, Color("4290fb")],
	[1.25, Color("4fc0ff")],
	[2.00, Color("4fffd5")],
	[2.50, Color("7cff4f")],
	[3.30, Color("f6f05c")],
	[4.20, Color("ff8068")],
	[4.90, Color("ff4e6f")],
	[5.80, Color("c645b8")],
	[6.70, Color("6563de")],
	[7.70, Color("18158e")],
	[9.00, Color.BLACK],
]
const TEXT_SPECTRUM := [
	[9.00, Color("f6f05c")],
	[9.90, Color("ff8068")],
	[10.60, Color("ff4e6f")],
	[11.50, Color("c645b8")],
	[12.40, Color("6563de")],
]

static func _sample(stops: Array, value: float) -> Color:
	for i in range(1, stops.size()):
		if value < stops[i][0]:
			var start: Color = stops[i - 1][1]
			return start.lerp(stops[i][1], inverse_lerp(stops[i - 1][0], stops[i][0], value))
	return stops[-1][1]

static func _rounded(stars: float) -> float:
	return roundf(stars * 100.0) / 100.0

static func fill(stars: float) -> Color:
	var value := _rounded(stars)
	return UNRATED if value < SPECTRUM[0][0] else _sample(SPECTRUM, value)

static func ink(stars: float) -> Color:
	var value := _rounded(stars)
	if value < DARK_BADGE:
		return Color(Color.BLACK, 0.75)
	if value < TEXT_SPECTRUM[0][0]:
		return Color("ffd966")
	return _sample(TEXT_SPECTRUM, value)

static func rim(stars: float, opacity: float) -> Color:
	return Color(ink(stars), opacity) if _rounded(stars) >= DARK_BADGE else Color.TRANSPARENT

## Thin marks and text drawn directly on a dark surface need a brighter foreground.
static func accent(stars: float) -> Color:
	var tone := ink(stars) if _rounded(stars) >= DARK_BADGE else fill(stars)
	var light := tone.srgb_to_linear()
	var luminance := light.get_luminance()
	if luminance >= MIN_ACCENT_LUMINANCE:
		return tone
	var lift := inverse_lerp(luminance, 1.0, MIN_ACCENT_LUMINANCE)
	return light.lerp(Color.WHITE, lift).linear_to_srgb()

## Zero on the range control means no lower bound, not a missing rating.
static func track(max_stars: float) -> Gradient:
	var gradient := Gradient.new()
	gradient.set_color(0, SPECTRUM[0][1])
	gradient.set_color(1, fill(max_stars))
	for stop: Array in SPECTRUM:
		if stop[0] < max_stars:
			gradient.add_point(stop[0] / max_stars, stop[1])
	return gradient
