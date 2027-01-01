extends BaseButton
## The keycap carries both the symbol and its searchable acronym. Its hit area stays fixed.

const UI := preload("res://pages/song_select/palette.gd")
const CAP := preload("res://pages/play/mods/art/keycap.svg")
const SLOPE := 0.21
const IDLE := Color("e6e7f4")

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
var _caption := UI.panel(Color.TRANSPARENT, 8)
var _focus := UI.panel(Color.TRANSPARENT, 11, Color.WHITE, 2)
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

func _switch_width() -> float:
	return 77.0 + _extension * 15.0

func _place() -> void:
	var width := _switch_width()
	$Art.position.x = roundf((width - $Art.size.x) * 0.5)
	$Code.position.x = roundf((width - $Code.size.x) * 0.5)
	$Name.offset_left = width + 18.0
	$Brief.offset_left = width + 12.0
	queue_redraw()

func set_active(value: bool, conflicts: String) -> void:
	replaces = conflicts
	var changed := button_pressed != value or (not _down and not is_equal_approx(_extension, float(value)))
	set_pressed_no_signal(value)
	_tint()
	if changed:
		_slide()

func show_match(matched: bool, first: bool) -> void:
	disabled = not matched
	visible = matched
	_target = first
	_tint()

func _tint() -> void:
	var over := is_hovered() or has_focus(true) or _target
	var dim := not replaces.is_empty() and not over
	$Art.modulate = accent if button_pressed else IDLE
	$Name.modulate = Color("151425") if button_pressed else (Color("a7a9c1") if dim else Color.WHITE)
	$Brief.modulate = Color("303044") if button_pressed else (Color("9397b0") if dim else Color("c3c5da"))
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
		_base.bg_color = accent.darkened(0.13 if over else 0.21)
		_face.bg_color = accent.lightened(0.17) if over else accent
	else:
		_base.bg_color = Color("323348") if over else Color("1e2033")
		_face.bg_color = Color("43465e") if over else Color("2a2d43")
		if not replaces.is_empty() and not over:
			_base.bg_color = Color("181a2c")
			_face.bg_color = Color("202339")
	if _down:
		_face.bg_color = _face.bg_color.darkened(0.12)
	draw_style_box(_base, rect)
	draw_style_box(_face, Rect2(width, 0, size.x - width, size.y))
	if button_pressed:
		UI.icon(self, "check", Vector2(size.x - 24, 22), 23, Color("171726"))
	if has_focus(true) or _target:
		_focus.border_color = Color.WHITE if button_pressed or has_focus(true) else accent
		draw_style_box(_focus, rect.grow(2.0))
	draw_set_transform(Vector2.ZERO)
	var center := Vector2(width * 0.5, size.y * 0.5)
	var cap_color := Color("474b65").lerp(accent, 0.20 if over else 0.065)
	if not replaces.is_empty() and not over:
		cap_color = Color("34364b")
	if button_pressed:
		cap_color = Color("18192b")
	draw_texture_rect(CAP, Rect2(center - Vector2(33, 30), Vector2(66, 60)), false, cap_color)
	_caption.bg_color = accent if button_pressed or over else Color("b5b9d3")
	draw_style_box(_caption, Rect2(center + Vector2(-16, 8), Vector2(32, 16)))
