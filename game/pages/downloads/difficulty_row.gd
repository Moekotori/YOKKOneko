extends BaseButton
## Keep the hit rectangle still while the selected difficulty moves out of the stack.
const Style := preload("res://pages/downloads/style.gd")
const UI := preload("res://pages/song_select/palette.gd")
var _motion := false
var _tone := Color.WHITE
var _mode := ""
var _badge: Dictionary
var _gauge := 0.0
var _label := Label.new()
var _plate := UI.panel(Color("242742dc"), 14, Color("ebefff1a"))
var _pointer: Tween
var _weight := 0.0:
	set(value):
		_weight = value
		_plate.bg_color = Color("20233ae5").lerp(Color(_tone * 0.33 + Color("151733"), 0.98), value)
		_plate.border_color = Color("e6eaff1c").lerp(_tone, value)
		_plate.shadow_color = Color(_tone, value * 0.26)
		_plate.shadow_size = roundi(9 * value)
		_layout()
		queue_redraw()

func configure(map: Dictionary, game: String, motion: bool, scale_end: float) -> void:
	custom_minimum_size = Vector2(0, 85)
	toggle_mode = true
	focus_mode = FOCUS_ALL
	mouse_default_cursor_shape = CURSOR_POINTING_HAND
	_motion = motion
	_tone = Style.rating_color(game, map.rating)
	_mode = "%dK" % map.keys
	var unit := "Lv" if game == "Bms" else ("DR" if game == "Quaver" else "star")
	_badge = {"unit": unit if map.rating > 0 else "unrated", "level": map.rating, "keys": map.keys}
	_gauge = clampf(map.rating / scale_end, 0, 1)
	var title: String = map.name
	for prefix: String in ["[" + _mode + "]", "(" + _mode + ")", _mode + " "]:
		if title.to_upper().begins_with(prefix):
			title = title.substr(prefix.length()).strip_edges()
			break
	_label.text = title if title else tr("download.detail")
	_label.auto_translate_mode = Node.AUTO_TRANSLATE_MODE_DISABLED
	_label.theme_type_variation = &"Heading"
	_label.clip_text = true
	_label.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	_label.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	_label.mouse_filter = MOUSE_FILTER_IGNORE
	_label.add_theme_font_size_override("font_size", 23)
	_label.add_theme_color_override("font_color", Style.TEXT)
	add_child(_label)
	tooltip_text = "    ".join([_mode, map.name, Style.rating_text(game, map.rating)])
	accessibility_name = tooltip_text
	resized.connect(_layout)
	for event in [mouse_entered, mouse_exited, focus_entered, focus_exited, button_down, button_up]:
		event.connect(_refresh)
	toggled.connect(func(_pressed: bool) -> void: _refresh())
	_layout()

func _layout() -> void:
	var start := 261.0 - 32.0 * _weight
	_label.position = Vector2(start, 0)
	_label.size = Vector2(maxf(size.x - start - 149.0, 1), size.y)

func _refresh() -> void:
	var target := 1.0 if button_pressed else (0.32 if is_hovered() or has_focus(true) else 0.0)
	if _pointer:
		_pointer.kill()
	if _motion and not is_equal_approx(_weight, target):
		_pointer = create_tween().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
		_pointer.tween_property(self, "_weight", target, 0.18)
	else:
		_weight = target

func _draw() -> void:
	if _badge.is_empty():
		return
	var y := size.y * 0.5
	var x := 54.0 - 32.0 * _weight
	_plate.set_border_width_all(2 if button_pressed else 1)
	draw_style_box(_plate, Rect2(x, 5, size.x - x - 12, size.y - 10))
	if button_pressed:
		var point := Vector2(x - 11, y)
		draw_colored_polygon(PackedVector2Array([point, point + Vector2(-11, -11),
			point + Vector2(-8, 0), point + Vector2(-11, 11)]), _tone)
	var badge := Rect2(x + 17, y - 19, 104, 38)
	if _badge.unit == "star":
		UI.badge(self, badge, _badge)
	else:
		draw_style_box(UI.panel(_tone, 19), badge)
		var caption: String = "—" if _badge.unit == "unrated" else _badge.unit + " " + String.num(_badge.level, 2).trim_suffix(".0")
		draw_string(get_theme_font("strong", "Song"), Vector2(badge.position.x, y + 7), caption,
			HORIZONTAL_ALIGNMENT_CENTER, badge.size.x, 19, UI.INK)
	UI.icon(self, "piano", Vector2(x + 148, y), 24, UI.LIGHT)
	draw_string(get_theme_font("strong", "Song"), Vector2(x + 167, y + 7), _mode,
		HORIZONTAL_ALIGNMENT_LEFT, 41, 20, UI.LIGHT)
	if _gauge > 0:
		for i in 10:
			var p := Vector2(size.x - 140 + i * 10.4, y + 9)
			var segment := PackedVector2Array([p, p + Vector2(7, 0), p + Vector2(13, -18), p + Vector2(6, -18)])
			draw_colored_polygon(segment, Color("edeaff22"))
			var amount := clampf(_gauge * 10 - i, 0, 1)
			if amount > 0:
				draw_colored_polygon(segment, Color(_tone, amount))
