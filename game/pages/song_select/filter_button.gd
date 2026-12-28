extends "res://pages/song_select/action.gd"
## The label and value share a single button and a matching slanted hit area.

const SURFACE := Color("2a2d42")
const LABEL := Color("393d54")
var items: Dictionary
var compact_items: Dictionary = {}
var selected := 0
var expanded := false:
	set(value):
		expanded = value
		queue_redraw()

var _face := face(SURFACE)
var _label := face(LABEL)

static func face(color: Color, border := Color.TRANSPARENT) -> StyleBoxFlat:
	var box := UI.panel(color, 6, border, 2)
	box.skew = Vector2(SLOPE, 0)
	return box

func select(value: int) -> void:
	selected = value
	accessibility_description = _value() if kind == "filters" else items[value]
	queue_redraw()

func _value() -> String:
	if kind == "filters":
		return tr("select.filters") + ("  %d" % selected if selected else "")
	return tr(compact_items.get(selected, items[selected]))

static func face_point(point: Vector2, height: float) -> Vector2:
	point.x += (point.y - height * 0.5) * SLOPE
	return point

func _has_point(point: Vector2) -> bool:
	return Rect2(Vector2.ZERO, size).has_point(face_point(point, size.y))

func _draw() -> void:
	var hover := 0.0 if disabled else amount
	var y := size.y * 0.5 + (1.0 if is_pressed() else 0.0)
	_face.bg_color = Color("423146") if expanded else SURFACE.lerp(Color("40445b"), hover)
	draw_style_box(_face, Rect2(Vector2.ZERO, size))
	var ink := UI.PINK if expanded else UI.LIGHT.lerp(Color.WHITE, hover)
	if kind == "options":
		for i in 3:
			draw_circle(Vector2(size.x * 0.5 + (i - 1) * 8, y), 2.2, Color(ink, 0.35) if disabled else ink, true, -1, true)
		return
	var start := 0.0
	if caption:
		var strong := get_theme_font("strong", "Song")
		var title := tr(caption)
		var width := strong.get_string_size(title, HORIZONTAL_ALIGNMENT_LEFT, -1, 16).x
		var cap := maxf(66, width + 28)
		_label.bg_color = Color("643951") if expanded else LABEL.lerp(Color("4c516a"), hover)
		draw_style_box(_label, Rect2(0, 0, cap, size.y))
		draw_string(strong, Vector2(0, y + 5.5), title, HORIZONTAL_ALIGNMENT_CENTER, cap, 16, ink)
		start = cap + 14
	elif glyph:
		UI.icon(self, glyph, Vector2(24, y), 21, ink)
		start = 43
	var font := get_theme_font("body", "Song")
	var value := _value()
	var room := size.x - start - 38
	var px := 17
	while px > 14 and font.get_string_size(value, HORIZONTAL_ALIGNMENT_LEFT, -1, px).x > room:
		px -= 1
	draw_string(font, Vector2(start, y + px * 0.34), value, HORIZONTAL_ALIGNMENT_LEFT, room,
			px, UI.PINK if selected != 0 else Color.WHITE)
	UI.icon(self, "up" if expanded else "down", Vector2(size.x - 21, y), 18, ink)
