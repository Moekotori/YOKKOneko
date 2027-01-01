extends BaseButton
## Stable columns let the player scan difficulty names and compare ratings.
const Style := preload("res://pages/downloads/style.gd")
const UI := preload("res://pages/song_select/palette.gd")
var _motion := false
var _tone: Color
var _mode: String
var _rating: String
var _stars := 0.0
var _label := Label.new()
var _plate := UI.panel(Color.TRANSPARENT, 10)
var _tween: Tween
var _weight := 0.0:
	set(value):
		_weight = value
		_plate.bg_color = Color(_tone, 0.115 * value)
		queue_redraw()

func configure(map: Dictionary, game: String, motion: bool) -> void:
	custom_minimum_size = Vector2(0, 64)
	toggle_mode = true
	focus_mode = FOCUS_ALL
	mouse_default_cursor_shape = CURSOR_POINTING_HAND
	_motion = motion
	_tone = Style.rating_color(game, map.rating, map.keys)
	_mode = "%dK" % map.keys
	_rating = Style.rating_text(game, map.rating)
	_stars = map.rating if _rating.begins_with("★ ") else 0.0
	_label.text = Style.difficulty_name(map)
	_label.auto_translate_mode = Node.AUTO_TRANSLATE_MODE_DISABLED
	_label.clip_text = true
	_label.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	_label.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	_label.mouse_filter = MOUSE_FILTER_IGNORE
	_label.add_theme_font_size_override("font_size", 22)
	add_child(_label)
	_label.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	_label.offset_left = 130
	_label.offset_right = -143
	tooltip_text = "    ".join([_mode, map.name, _rating])
	accessibility_name = tooltip_text
	for event in [mouse_entered, mouse_exited, focus_entered, focus_exited, button_down, button_up]:
		event.connect(_refresh)
	toggled.connect(func(_pressed: bool) -> void: _refresh())

func _refresh() -> void:
	var target := 1.0 if button_pressed else (0.48 if is_hovered() or has_focus(true) else 0.0)
	if _tween:
		_tween.kill()
	if _motion and not is_equal_approx(_weight, target):
		_tween = create_tween().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
		_tween.tween_property(self, "_weight", target, 0.14)
	else:
		_weight = target
	queue_redraw()

func _draw() -> void:
	var y := size.y * 0.5
	var font := get_theme_font("body", "Song")
	draw_style_box(_plate, Rect2(Vector2.ZERO, size))
	if button_pressed:
		draw_line(Vector2(3, 14), Vector2(3, size.y - 14), _tone, 4.0, true)
		for edge: float in [14.0, size.y - 14.0]:
			draw_circle(Vector2(3, edge), 2.0, _tone, true, -1, true)
	else:
		draw_line(Vector2(16, size.y - 1), Vector2(size.x - 16, size.y - 1), Color("ffffff0b"), 1)
	var mode_color := _tone if button_pressed else Style.DIM
	UI.icon(self, "piano", Vector2(33, y), 23, mode_color)
	draw_string(font, Vector2(55, y + 7), _mode, HORIZONTAL_ALIGNMENT_LEFT, 65, 20, mode_color)
	var right := size.x - 24.0
	if _stars > 0:
		UI.Badge.paint(self, Rect2(right - 94, y - 17, 94, 34), _stars, _rating.trim_prefix("★ "), button_pressed)
	else:
		draw_string(font, Vector2(right - 110, y + 7), _rating, HORIZONTAL_ALIGNMENT_RIGHT, 110, 21, _tone)
