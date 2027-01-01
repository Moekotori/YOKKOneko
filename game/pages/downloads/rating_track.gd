extends RefCounted
## Draw the spectrum once across the whole scale. Only the mask and grips move.
const Style := preload("res://pages/downloads/style.gd")
const PAD := 23.0
const HALF := 8.0
var _spectrum := GradientTexture1D.new()
var _scale := 0.0
var _thumb := Style.UI.panel(Style.TEXT, 5, Color("191521df"), 1, Color("09071177"), 3)
var _selected := Style.UI.panel(Color.WHITE, 5, Style.ACCENT, 2, Color("ff8bb34a"), 5)
var _frame := Style.UI.panel(Color("161320"), 4, Color("ffffff29"), 1)
var _grip := Style.UI.panel(Color("5a516b"), 1)

func set_scale(max_stars: float) -> void:
	if _scale == max_stars:
		return
	_scale = max_stars
	var gradient := Style.Difficulty.track(max_stars)
	# A dark indigo floor separates the upper end from the masked track.
	for i in gradient.get_point_count():
		var tone := gradient.get_color(i)
		var lift := 0.55 * (1.0 - smoothstep(0.0, 0.3, tone.get_luminance()))
		gradient.set_color(i, tone.lerp(Color("7267dd"), lift))
	_spectrum.gradient = gradient

func label_color(fraction: float) -> Color:
	return _spectrum.gradient.sample(fraction).lerp(Style.TEXT, 0.49)

func paint(node: Control, low: float, high: float, steps: int, active: int, hot: bool) -> void:
	var left := PAD
	var right := node.size.x - PAD
	var span := right - left
	if span <= 0:
		return
	var y := roundf(node.size.y * 0.5)
	node.draw_set_transform_matrix(Transform2D(Vector2.RIGHT, Vector2(-0.17, 1), Vector2(0, y)))
	node.draw_style_box(_frame, Rect2(left - 4, -HALF - 2, span + 8, 2 * HALF + 4))
	node.draw_texture_rect(_spectrum, Rect2(left, -HALF, span, HALF * 2), false)
	for i in range(1, steps):
		var x := roundf(left + span * i / steps)
		node.draw_line(Vector2(x, -HALF), Vector2(x, HALF), Color("17131e36"), 1, true)
	var shade := Color("1c192be3")
	if low > left:
		node.draw_rect(Rect2(left, -HALF, low - left, 2 * HALF), shade)
	if high < right:
		node.draw_rect(Rect2(high, -HALF, right - high, 2 * HALF), shade)
	if high > low:
		var rim := Color("ffffffb0" if hot or active >= 0 else "ffffff65")
		node.draw_line(Vector2(low, -HALF), Vector2(high, -HALF), rim, 1)
		node.draw_line(Vector2(low, HALF), Vector2(high, HALF), rim, 1)
	# The grips stay distinct even if both endpoints select exactly the same rating.
	_handle(node, low - 8.5, active == 0 or active == 2, hot)
	_handle(node, high + 8.5, active == 1 or active == 2, hot)
	node.draw_set_transform_matrix(Transform2D.IDENTITY)

func _handle(node: Control, x: float, active: bool, hot: bool) -> void:
	var height := 33 if active else (31 if hot else 28)
	node.draw_style_box(_selected if active else _thumb, Rect2(x - 8.5, -height * 0.5, 17, height))
	for dx in [-2, 2]:
		node.draw_style_box(_grip, Rect2(x + dx - 0.8, -5, 1.6, 10))
