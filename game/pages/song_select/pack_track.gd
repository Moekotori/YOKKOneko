extends BaseButton
const UI := preload("res://pages/song_select/palette.gd")
const SIZE := Vector2(570, 82)
const PHOTO := Vector2(98, 66)
var song := -1
var chart := -1
var cover: Texture2D:
	set(value):
		cover = value
		queue_redraw()
var _data: Dictionary
var _accent := UI.PINK
var _motion := true
var _hover := 0.0:
	set(value):
		_hover = value
		queue_redraw()
var _reveal: Tween
var _roll: Tween
var _base := UI.panel(Color("151932bc"), 16, Color("ebeaff18"))
var _light := UI.panel(Color.WHITE, 16)
var _points := PackedVector2Array()
var _uvs := PackedVector2Array()

func _ready() -> void:
	size = SIZE
	focus_mode = FOCUS_NONE
	mouse_default_cursor_shape = CURSOR_POINTING_HAND
	mouse_entered.connect(_light_up.bind(1.0))
	mouse_exited.connect(_light_up.bind(0.0))
	button_down.connect(queue_redraw)
	button_up.connect(queue_redraw)
	for corner in 4:
		var c := [Vector2(9, 9), Vector2(89, 9), Vector2(89, 57), Vector2(9, 57)][corner] as Vector2
		for j in 6:
			var p := c + 9 * Vector2.from_angle(PI + PI * 0.5 * (corner + j * 0.2))
			_points.append(p + Vector2(8, 8))
			_uvs.append(p / PHOTO)

func show_track(data: Dictionary, art: Texture2D, accent: Color, motion: bool, stagger: int, direction: int) -> void:
	_data = data
	song = data.id
	chart = data.index
	cover = art
	_accent = accent
	_motion = motion
	if not motion:
		_light_up(1.0 if is_hovered() else 0.0)
	tooltip_text = "%s  ·  %s" % [data.title, data.artist] if data.title.length() > 20 or data.artist.length() > 30 else ""
	if _reveal:
		_reveal.kill()
	position.x = 0.0
	modulate.a = 1.0
	if motion and stagger >= 0:
		_reveal = create_tween().set_parallel().set_trans(Tween.TRANS_QUART).set_ease(Tween.EASE_OUT)
		_reveal.tween_property(self, "position:x", 0, 0.28).from(-35).set_delay(stagger * 0.034)
		_reveal.tween_property(self, "modulate:a", 1.0, 0.19).from(0.0).set_delay(stagger * 0.034)
	elif motion and direction != 0:
		_reveal = create_tween().set_parallel().set_trans(Tween.TRANS_QUART).set_ease(Tween.EASE_OUT)
		_reveal.tween_property(self, "position:y", position.y, 0.19).from(position.y + direction * 25.0)
		_reveal.tween_property(self, "modulate:a", 1.0, 0.13).from(0.4)

func _light_up(value: float) -> void:
	if _roll:
		_roll.kill()
	if _motion:
		_roll = create_tween().set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_OUT)
		_roll.tween_property(self, "_hover", value, 0.15)
	else:
		_hover = value

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED:
		queue_redraw()

func _draw() -> void:
	if _data.is_empty():
		return
	draw_set_transform(Vector2(_hover * 10.0, 2.0 if is_pressed() else 0.0))
	draw_style_box(_base, Rect2(Vector2.ZERO, SIZE))
	if _hover > 0.0:
		_light.bg_color = Color(_accent, 0.17 * _hover)
		draw_style_box(_light, Rect2(Vector2.ZERO, SIZE))
	if cover:
		var scale_uv := PHOTO / cover.get_size()
		scale_uv /= maxf(scale_uv.x, scale_uv.y)
		var uv := PackedVector2Array()
		for point in _uvs:
			uv.append((point - Vector2.ONE * 0.5) * scale_uv / (1.0 + 0.07 * _hover) + Vector2.ONE * 0.5)
		draw_polygon(_points, PackedColorArray([Color.WHITE]), uv, cover)
	else:
		draw_colored_polygon(_points, Color(_accent, 0.13))
		UI.icon(self, "disc", Vector2(57, 41), 32, _accent)
	var strong := get_theme_font("strong", "Song")
	var body := get_theme_font("body", "Song")
	var count: String = tr("select.pack_charts") % _data.count if _data.count > 1 else "%dK" % _data.keys
	var width := maxf(74, ceilf(strong.get_string_size(count, HORIZONTAL_ALIGNMENT_LEFT, -1, 18).x))
	var space := 520 - width - 16 - 124
	draw_string(strong, Vector2(124, 37), _data.title, HORIZONTAL_ALIGNMENT_LEFT, space, 25)
	draw_string(body, Vector2(124, 62), _data.artist, HORIZONTAL_ALIGNMENT_LEFT, space, 18, UI.MUTED)
	draw_string(strong, Vector2(520 - width, 47), count, HORIZONTAL_ALIGNMENT_RIGHT, width, 18, _accent)
	UI.icon(self, "forward", Vector2(542 + _hover * 5, 41), 19, UI.LIGHT)
