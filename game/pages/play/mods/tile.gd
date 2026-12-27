extends BaseButton
## A row has a fixed target. Only its inset switch and text move on selection.

const UI := preload("res://pages/song_select/palette.gd")
const SLOPE := 0.135
const IDLE := Color("d7daeb")

var code: String
var accent: Color
var replaces := ""
var display_name: String:
	get: return $Name.text
var stamp: Texture2D:
	get: return $Art.texture
var motion := true:
	set(value):
		motion = value
		if not value:
			_settle()

var _base := UI.panel(Color.TRANSPARENT, 10)
var _face := UI.panel(Color.TRANSPARENT, 9)
var _focus := UI.panel(Color.TRANSPARENT, 11, Color.WHITE, 2)
var _spacious := false
var _target := false
var _down := false
var _tween: Tween
var _extension := 0.0:
	set(value):
		_extension = value
		_place()

func configure(short_name: String, title: String, sheet: Texture2D, index: int, color: Color) -> void:
	code = short_name
	accent = color
	var region := AtlasTexture.new()
	region.atlas = sheet
	region.region = Rect2(index * 256, 0, 256, 256)
	region.filter_clip = true
	$Art.texture = region
	$Name.text = title
	$Brief.text = "mods.brief." + code
	$Code.text = code
	accessibility_name = title + " " + code
	accessibility_description = "mods.desc." + code
	button_down.connect(_press.bind(true))
	button_up.connect(_press.bind(false))
	hidden.connect(_settle)
	for event in [mouse_entered, mouse_exited, focus_entered, focus_exited]:
		event.connect(_tint)

func set_spacious(value: bool) -> void:
	if _spacious == value:
		return
	_spacious = value
	custom_minimum_size.y = 112 if value else 68
	var half := 31 if value else 23
	$Art.offset_top = -half
	$Art.offset_bottom = half
	$Art.pivot_offset = Vector2.ONE * half
	$Name.add_theme_font_size_override("font_size", 28 if value else 22)
	$Name.offset_top = -38 if value else -29
	$Name.offset_bottom = 2
	$Brief.add_theme_font_size_override("font_size", 19 if value else 17)
	$Brief.offset_top = 5 if value else 1
	$Brief.offset_bottom = 35 if value else 26
	_settle()

func _switch_width() -> float:
	return (82.0 if _spacious else 60.0) + _extension * 12.0

func _place() -> void:
	var width := _switch_width()
	$Art.offset_left = width * 0.5 - $Art.pivot_offset.x
	$Art.offset_right = width * 0.5 + $Art.pivot_offset.x
	$Name.offset_left = width + 17.0
	$Brief.offset_left = width + 13.0
	queue_redraw()

func set_active(value: bool, conflicts: String) -> void:
	replaces = conflicts
	var changed := button_pressed != value or (not _down and not is_equal_approx(_extension, float(value)))
	set_pressed_no_signal(value)
	_tint()
	if changed:
		_slide()

func show_match(matched: bool, first: bool, searching: bool) -> void:
	disabled = not matched
	_target = first
	$Code.visible = searching and matched
	_tint()

func _tint() -> void:
	var over := is_hovered() or has_focus(true) or _target
	var ink := Color.WHITE if over else IDLE
	if button_pressed:
		ink = accent.darkened(0.77)
	$Art.modulate = ink
	$Name.modulate = ink if button_pressed else Color.WHITE
	$Brief.modulate = Color(ink, 0.85) if button_pressed else Color("d9dced" if over else "b4b9d1")
	$Code.modulate = Color(ink, 0.85)
	if not replaces.is_empty() and not over:
		$Art.modulate = Color("9196b1")
		$Name.modulate = Color("b5b9cf")
		$Brief.modulate = Color("9397b0")
	queue_redraw()

func _press(down: bool) -> void:
	_down = down
	_slide()

func _settle() -> void:
	if _tween:
		_tween.kill()
		_tween = null
	_down = false
	_extension = float(button_pressed)
	$Art.scale = Vector2.ONE

func _slide() -> void:
	if _tween:
		_tween.kill()
	if not motion or not is_visible_in_tree():
		_settle()
		return
	var target := 0.48 if _down else float(button_pressed)
	var duration := 0.075 if _down else 0.155
	_tween = create_tween().set_parallel().set_trans(Tween.TRANS_QUART).set_ease(Tween.EASE_OUT)
	_tween.tween_property(self, "_extension", target, duration)
	_tween.tween_property($Art, "scale", Vector2.ONE * (0.87 if _down else 1.0), duration)

func _has_point(point: Vector2) -> bool:
	point.x += SLOPE * (point.y - size.y * 0.5)
	return Rect2(Vector2.ZERO, size).has_point(point)

func _draw() -> void:
	var over := is_hovered() or has_focus(true) or _target
	var shift := Vector2(SLOPE * size.y * 0.5, 0)
	draw_set_transform_matrix(Transform2D(Vector2.RIGHT, Vector2(-SLOPE, 1), shift))
	var rect := Rect2(Vector2.ZERO, size)
	var width := _switch_width()
	if button_pressed:
		_base.bg_color = accent.darkened(0.16 if over else 0.24)
		_face.bg_color = accent.lightened(0.14) if over else accent
	else:
		_base.bg_color = Color("313550") if over else Color("202239")
		_face.bg_color = Color("444964") if over else Color("2b2e48")
		if not replaces.is_empty() and not over:
			_base.bg_color = Color("181a2c")
			_face.bg_color = Color("202339")
	if _down:
		_face.bg_color = _face.bg_color.darkened(0.12)
	draw_style_box(_base, rect)
	draw_style_box(_face, Rect2(width, 0, size.x - width, size.y))
	if button_pressed and not $Code.visible:
		UI.icon(self, "check", Vector2(size.x - 24, 22), 23, accent.darkened(0.70))
	if has_focus(true) or _target:
		draw_style_box(_focus, rect.grow(2.0))
