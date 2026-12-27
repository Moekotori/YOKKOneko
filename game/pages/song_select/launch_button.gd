extends "res://pages/song_select/footer_button.gd"
## The launch button shares the selected song's white face and pink edge.

const CHEVRON := preload("res://pages/song_select/launch.svg")

func _ready() -> void:
	super._ready()
	mouse_entered.connect($Delay.start.bind(-1.0))
	mouse_exited.connect(_hide_hint)
	button_down.connect(_hide_hint)
	hidden.connect(_hide_hint)
	$Delay.timeout.connect(_show_hint)

func _show_hint() -> void:
	if not disabled and is_hovered():
		$Hint.text = tooltip_text
		$Hint.show()

func _hide_hint() -> void:
	$Delay.stop()
	$Hint.hide()

func _get_tooltip(_at_position: Vector2) -> String:
	return ""

func _draw() -> void:
	var hover := 0.0 if disabled else amount
	var push := 2.0 if is_pressed() else 0.0
	_draw_face(hover)
	var ink := Color("a6a7bf") if disabled else UI.INK
	var label := tr(caption)
	var font := get_theme_font("font") if label.is_valid_ascii_identifier() else get_theme_font("grade", "Song")
	var width := size.x - 126
	var px := font_size
	while px > 18 and font.get_string_size(label, HORIZONTAL_ALIGNMENT_LEFT, -1, px).x > width:
		px -= 1
	var baseline := Vector2(42 - hover * 4, size.y * 0.5 + px * 0.38 + push)
	draw_string(font, baseline, label, HORIZONTAL_ALIGNMENT_CENTER, width, px, ink)

	var center := Vector2(size.x - 76 + hover * 9, size.y * 0.5 + push)
	var tail := Color("ffafc8").lerp(UI.PINK, hover)
	var tip := Color("ed4882").lerp(Color("dd2869"), hover)
	draw_texture_rect(CHEVRON, Rect2(center - Vector2(22, 16), Vector2(26, 32)), false, ink if disabled else tail)
	draw_texture_rect(CHEVRON, Rect2(center - Vector2(4, 16), Vector2(26, 32)), false, ink if disabled else tip)

func _draw_face(hover: float) -> void:
	var corner := Vector2(size.y * SLOPE, 0)
	var bottom := Vector2(0, size.y)
	var edge := Vector2(8 + 6 * hover, 0)
	var paper := Color("34354b") if disabled else Color("fffbfc").lerp(Color.WHITE, hover)
	var accent := Color("676a84") if disabled else UI.PINK
	draw_colored_polygon(PackedVector2Array([corner, Vector2(size.x, 0), size, bottom]), paper)
	draw_colored_polygon(PackedVector2Array([corner, corner + edge, bottom + edge, bottom]), accent)
	var inset := Vector2(-SLOPE, 1)
	draw_line(corner + inset, bottom - inset, accent, 1.0, true)
	draw_line(corner + edge + inset, bottom + edge - inset, accent, 1.0, true)
