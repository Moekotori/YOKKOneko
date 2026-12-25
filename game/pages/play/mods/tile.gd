extends BaseButton

const UI := preload("res://pages/song_select/palette.gd")
var motion := true
var _tween: Tween
var _down := false
var _focus := UI.panel(Color.TRANSPARENT, 22, Color("ffd9ebbf"), 2)
var _lift := 0.0:
	set(value):
		_lift = value
		$Art.scale = Vector2.ONE * (1.0 + value * 0.092)
		$Art.rotation = -0.07 * value
		$Art.position.y = 10.0 - value * 7.0
		queue_redraw()

func configure(code: String, sheet: Texture2D, index: int, animate: bool) -> void:
	motion = animate
	var stamp := AtlasTexture.new()
	stamp.atlas = sheet
	stamp.region = Rect2(index * 256, 0, 256, 256)
	stamp.filter_clip = true
	$Art.texture = stamp
	$Name.text = "mods." + code
	var font: Font = $Name.get_theme_font("font")
	var width := font.get_string_size(tr($Name.text), HORIZONTAL_ALIGNMENT_LEFT, -1, 25).x
	if width > 158:
		$Name.add_theme_font_size_override("font_size", floori(25 * 158 / width))
	$Code.text = code
	$Code.add_theme_font_override("font", get_theme_font("grade", "Song"))
	button_down.connect(_press.bind(true))
	button_up.connect(_press.bind(false))
	for event in [mouse_entered, mouse_exited, focus_entered, focus_exited]:
		event.connect(_feedback)

func set_active(value: bool) -> void:
	set_pressed_no_signal(value)
	$Code.modulate = UI.PINK if value else UI.MUTED
	$Name.add_theme_color_override("font_color", UI.INK if value else UI.LIGHT)
	$Name.position.x = 11 if value else 3
	queue_redraw()

func _press(down: bool) -> void:
	_down = down
	_feedback()

func _feedback() -> void:
	queue_redraw()
	if not motion:
		return
	if _tween:
		_tween.kill()
	var over := is_hovered() or has_focus(true)
	_tween = create_tween().set_trans(Tween.TRANS_QUART if _down else Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)
	_tween.tween_property(self, "_lift", -0.65 if _down else (1.0 if over else 0.0), 0.07 if _down else 0.22)

func _draw() -> void:
	var over := is_hovered() or has_focus(true)
	if button_pressed or over:
		# Match the illuminated wedge on the song-select bar.
		var corners := PackedVector2Array([Vector2(49, 0), Vector2(223, 0), Vector2(190, 186), Vector2(9, 186)])
		var fade := Color(UI.PINK, 0)
		var base := Color(UI.PINK, 0.21 if button_pressed else 0.11)
		draw_polygon(corners, PackedColorArray([fade, fade, base, base]))
	if button_pressed:
		var font: Font = $Name.get_theme_font("font")
		var px: int = $Name.get_theme_font_size("font_size")
		var width := font.get_string_size(tr($Name.text), HORIZONTAL_ALIGNMENT_LEFT, -1, px).x
		var left := maxf(4, (size.x - maxf(124, width + 60)) * 0.5)
		var right := size.x - left
		var band := PackedVector2Array([Vector2(left+10, 152), Vector2(right, 152),
			Vector2(right-10, 190), Vector2(left, 190)])
		var hot := Color("ff619f")
		draw_polygon(band, PackedColorArray([UI.PINK, hot, hot, UI.PINK]))
		UI.icon(self, "check", Vector2(left + 22, 171), 21, UI.INK)
		UI.icon(self, "spark", Vector2(37, 39 - _lift * 4), 18, UI.PINK)
		UI.icon(self, "spark", Vector2(187, 116 + _lift * 4), 22, Color("ffdf77"))
	elif over:
		draw_line(Vector2(26, 186), Vector2(190, 186), Color(UI.PINK, 0.7), 2.0, true)
	if has_focus(true) and not is_hovered():
		draw_style_box(_focus, Rect2(Vector2.ZERO, size))
