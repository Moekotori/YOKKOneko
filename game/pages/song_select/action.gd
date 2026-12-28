extends BaseButton

const UI := preload("res://pages/song_select/palette.gd")
const NEKO := preload("res://pages/song_select/neko.svg")
const SLOPE := 0.37
@export var glyph := ""
@export var pixels := 28
@export var caption := ""
@export var kind := ""
@export var font_size := 21
var active_color := UI.PINK
var active := false:
	set(value):
		active = value
		queue_redraw()
var amount := 0.0:
	set(value):
		amount = value
		queue_redraw()
var motion := true:
	set(value):
		if value and not motion:
			queue_redraw()
		motion = value
		if not value and is_node_ready():
			_light(float(is_hovered() or has_focus(true)))
var _tween: Tween
var _focus := UI.panel(Color("ffffff12"), 15, Color("ffd7e3a8"), 2)
var _over := UI.panel(Color("ffffff12"), 14)

func _ready() -> void:
	for event in [mouse_entered, mouse_exited, focus_entered, focus_exited]:
		event.connect(_feedback)
	hidden.connect(_light.bind(0.0))
	button_down.connect(queue_redraw)
	button_up.connect(queue_redraw)

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED:
		queue_redraw()

func _feedback() -> void:
	_light(float(is_hovered() or has_focus(true)))
	queue_redraw()

func _light(value: float) -> void:
	if _tween:
		_tween.kill()
	if motion and is_visible_in_tree() and not is_equal_approx(amount, value) \
			and preload("res://components/motion/preference.gd").of(self).enabled:
		_tween = create_tween().set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_OUT)
		_tween.tween_property(self, "amount", value, 0.14)
	else:
		amount = value

func set_icon(value: String) -> void:
	glyph = value
	queue_redraw()

func set_caption(value: String) -> void:
	caption = value
	queue_redraw()

func _draw() -> void:
	var glow := amount if not disabled else 0.0
	var center := size / 2
	var pressed_offset := 2.0 if is_pressed() else 0.0
	var tone := active_color if active else UI.LIGHT.lerp(Color.WHITE, glow)
	if disabled:
		tone.a = 0.31
	if kind in ["start", "back", "brand"]:
		_wedge(glow, pressed_offset)
		return
	if kind == "breadcrumb":
		draw_style_box(_over, Rect2(Vector2.ZERO, size))
		UI.icon(self, "back", Vector2(28 - 4 * glow, center.y), 25, UI.PINK)
		UI.icon(self, "up", Vector2(size.x - 25, center.y), 23, UI.LIGHT)
		return
	if kind not in ["tab", "segment", "choice"] and glow > 0:
		draw_set_transform(Vector2.ZERO)
		draw_style_box(_over, Rect2(Vector2(3, 4), size - Vector2(6, 8)))
	if kind == "choice":
		if has_focus(true):
			draw_circle(Vector2(center.x, center.y + font_size * 0.92), 2.5, tone, true, -1, true)
	elif has_focus():
		draw_style_box(_focus, Rect2(Vector2(2, 1), size - Vector2(4, 2)))
	center.y += pressed_offset
	if not caption:
		UI.icon(self, glyph, center + Vector2(1 if glyph == "play" else 0, 0), pixels + glow * 2, tone)
		return
	var font := get_theme_font("strong" if kind in ["segment", "choice"] else "body", "Song")
	var label := tr(caption)
	var width := font.get_string_size(label, HORIZONTAL_ALIGNMENT_LEFT, -1, font_size).x
	var group := width + (pixels + 11 if glyph else 0)
	var x := center.x - group / 2
	if glyph:
		UI.icon(self, glyph, Vector2(x + pixels / 2.0, center.y), pixels + glow * 1.6, tone)
		x += pixels + 11
	draw_string(font, Vector2(x, center.y + 0.34 * font_size), label, HORIZONTAL_ALIGNMENT_LEFT, -1, font_size, tone)

func _wedge(glow: float, push: float) -> void:
	var start := kind == "start"
	var x := size.x
	var y := size.y
	var notch := y * SLOPE
	var points := PackedVector2Array([Vector2(notch, 0), Vector2(x, 0), size, Vector2(0, y)]) if start else PackedVector2Array([Vector2.ZERO, Vector2(x, 0), Vector2(x - notch, y), Vector2(0, y)])
	var a := Color("ff9ac0") if start else Color("462a48" if kind == "back" else "36253e")
	var b := Color("ff669c") if start else Color("6a3459" if kind == "back" else "492846")
	if disabled:
		a = Color("514361")
		b = Color("665070")
	else:
		a = a.lightened(0.16 * glow)
		b = b.lightened(0.10 * glow)
	draw_polygon(points, PackedColorArray([a, b, b, a]))
	var uv := PackedVector2Array()
	for point in points:
		uv.push_back((point + Vector2(glow * 20, 0)) / UI.FACETS.get_size())
	draw_polygon(points, PackedColorArray([Color(1, 1, 1, 0.23 if start else 0.08)]), uv, UI.FACETS)
	draw_line(points[0], points[1], Color("ffffff38"), 2.0, true)
	if start:
		var launch := caption in ["", "select.enter_group", "select.launch"]
		if launch:
			var slope := Vector2(-notch, y)
			for i in 3:
				var line := Vector2(notch + 22.0 + i * 10.0 + 8 * glow, 0)
				draw_line(line, line + slope, Color(1, 1, 1, 0.21 - i * 0.05), 5.0, true)
			draw_line(points[0], points[3], Color("ffd6e7"), 2.0, true)
		var font := get_theme_font("grade" if launch else "strong", "Song")
		var label := tr(caption if caption else "select.launch")
		var px := font_size if caption else 40
		var inset := 76 if launch else 54
		while px > 15 and font.get_string_size(label, HORIZONTAL_ALIGNMENT_LEFT, -1, px).x > x - inset - 50:
			px -= 1
		draw_string(font, Vector2(42 - glow * 4, y / 2 + px * 0.35 + push), label, HORIZONTAL_ALIGNMENT_CENTER, x - inset - 50, px, UI.INK)
		UI.icon(self, glyph if glyph else "forward", Vector2(x - inset + glow * 9, y / 2 + push), 39 if launch else 32, UI.INK)
	elif kind == "back":
		var center := Vector2(x * 0.42 - glow * 7, y / 2 + push)
		UI.icon(self, "back", center, 44, UI.PINK.lightened(0.22 * glow))
	else:
		draw_set_transform(Vector2(55, y / 2 + push), -0.14 + 0.14 * glow)
		draw_texture_rect(NEKO, Rect2(-21, -18, 42, 36), false)
		UI.icon(self, "spark", Vector2(28, -17), 12 + glow * 6, Color("ffdc94"))
