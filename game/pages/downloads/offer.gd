extends BaseButton

signal inspect(index: int)
signal requested(index: int)
signal source_requested(index: int)
const Style := preload("res://pages/downloads/style.gd")
const UI := preload("res://pages/song_select/palette.gd")
var _normal := UI.panel(Style.SURFACE, 10, Color("ffffff14"), 1)
var _over := UI.panel(Color("393253"), 10, Color("ffb4d277"), 1)
var _focus := UI.panel(Color.TRANSPARENT, 11, Style.ACCENT, 2)
var _website := false
var _motion := false
var _bands := PackedColorArray()
var _art: Texture2D
var _scale_step := -1
var _touch := OS.has_feature("mobile") or DisplayServer.is_touchscreen_available()
var _fade: Tween
var _revealed := false

func _ready() -> void:
	pressed.connect(func() -> void: inspect.emit(get_index()))
	$Fetch.pressed.connect(_quick_action)
	$Text/Stats/Bands.draw.connect(_draw_bands)
	for control: BaseButton in [self, $Fetch]:
		control.mouse_entered.connect(_reveal)
		control.focus_entered.connect(_reveal)
		# Recheck after the pointer or keyboard focus has crossed into the child.
		control.mouse_exited.connect(_reveal, CONNECT_DEFERRED)
		control.focus_exited.connect(_reveal, CONNECT_DEFERRED)
	_reveal(true)

func _hot() -> bool:
	return not disabled and (is_hovered() or has_focus(true) or $Fetch.is_hovered() or $Fetch.has_focus(true))

func _reveal(immediate := false) -> void:
	queue_redraw()
	$Art.highlight(_hot(), _motion and not immediate)
	var show_action: bool = _touch or $Fetch.active or _hot()
	if show_action == _revealed and not immediate:
		return
	_revealed = show_action
	$Fetch.mouse_filter = MOUSE_FILTER_STOP if show_action else MOUSE_FILTER_IGNORE
	if _fade:
		_fade.kill()
	var opacity := 1.0 if show_action else 0.0
	if immediate or not _motion:
		$Fetch.modulate.a = opacity
	else:
		_fade = create_tween().set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_OUT)
		_fade.tween_property($Fetch, "modulate:a", opacity, 0.12)

func fit(columns: int, height: int) -> void:
	custom_minimum_size.y = height
	$Text.add_theme_constant_override("separation", 0 if height < 104 else 2)
	$Text/Gap.custom_minimum_size.y = clampi((height - 98) / 4, 0, 7)
	var step := mini(4 - columns, 1 if height < 110 else 2)
	if step == _scale_step:
		return
	_scale_step = step
	$Text/Title.add_theme_font_size_override("font_size", 21 + step * 2)
	$Text/Artist.add_theme_font_size_override("font_size", 17 + step * 2)
	for label: Label in [$Text/Stats/Keys, $Text/Stats/Summary]:
		label.add_theme_font_size_override("font_size", 16 + step * 2)
	$Fetch.offset_left = -51 - step * 5
	$Fetch.offset_top = -25 - step * 3
	$Fetch.offset_bottom = -$Fetch.offset_top
	$Fetch.pixels = 22 + step * 2
	$Fetch.queue_redraw()
	# Only the lower two lines share space with the action. Long titles keep the full width.
	var inset := StyleBoxEmpty.new()
	inset.content_margin_right = $Text.offset_right - $Fetch.offset_left
	$Text/Artist.add_theme_stylebox_override("normal", inset)
	$Text/Stats/Summary.add_theme_stylebox_override("normal", inset)
	_fit_title()

func _fit_title() -> void:
	if $Text/Stats.visible:
		$Text/Title.remove_theme_stylebox_override("normal")
	else:
		$Text/Title.add_theme_stylebox_override("normal", $Text/Artist.get_theme_stylebox("normal"))

func _draw() -> void:
	if not $Art.visible:
		draw_style_box(_over if _hot() else _normal, Rect2(Vector2.ZERO, size))
	if has_focus(true) and not disabled:
		draw_style_box(_focus, Rect2(Vector2(-2, -2), size + Vector2(4, 4)))

func _draw_bands() -> void:
	var node := $Text/Stats/Bands as Control
	for i in _bands.size():
		var p := Vector2(i * 7, node.size.y / 2 + 7)
		node.draw_colored_polygon(PackedVector2Array([p, p + Vector2(5, 0),
			p + Vector2(10, -14), p + Vector2(5, -14)]), _bands[i])

func present(data: Dictionary, motion: bool) -> void:
	_motion = motion
	$Fetch.motion = motion
	$Text/Title.text = data.title
	$Text/Artist.text = Style.artist(data)
	$Text/Stats/Keys.text = data.keys
	$Text/Stats/Keys.visible = not data.keys.is_empty()
	_bands.clear()
	for i in mini(10, data.maps.size()):
		_bands.append(Style.rating_color(data.game, data.maps[i].rating))
	$Text/Stats/Bands.visible = not _bands.is_empty()
	$Text/Stats/Bands.custom_minimum_size.x = _bands.size() * 7 + 3
	$Text/Stats/Bands.queue_redraw()
	$Text/Stats/Summary.text = data.credit if data.maps.is_empty() else data.rating
	if data.get("tag", ""):
		$Text/Stats/Summary.text = data.summary + ("   ·   " + data.credit if data.credit else "")
	var color := _bands[0].lightened(0.23) if _bands.size() == 1 else Color("deddf6")
	$Text/Stats/Summary.add_theme_color_override("font_color", color)
	$Text/Stats.visible = not data.maps.is_empty() or not $Text/Stats/Summary.text.is_empty()
	$Text/Gap.visible = $Text/Stats.visible
	_fit_title()
	_website = data.file.is_empty() and not data.get("pending", false)
	tooltip_text = data.title + "\n" + $Text/Artist.text
	accessibility_name = data.title + "   " + $Text/Artist.text + "   " + data.keys + "   " + $Text/Stats/Summary.text
	_art = data.get("art")
	$Sleeve.visible = _art == null
	$Sleeve.present(data.title, null, false, data.get("tag", ""))
	$Art.present(_art, false)
	mark_saved(data.installed)
	lock(false)
	show()

func set_art(texture: Texture2D) -> void:
	_art = texture
	$Sleeve.visible = texture == null
	$Art.present(texture, _motion)

func art() -> Texture2D:
	return _art

func reset() -> void:
	_art = null
	$Art.present(null, false)
	$Sleeve.present("")
	hide()
	_reveal(true)

func mark_saved(value: bool) -> void:
	$Fetch.set_icon("check" if value else ("external" if _website else "download"))
	$Fetch.active = value
	$Fetch.tooltip_text = "download.select" if value else ("download.source" if _website else "download.get")
	$Fetch.accessibility_name = $Fetch.tooltip_text
	_reveal(true)

func lock(busy: bool) -> void:
	disabled = busy
	$Fetch.disabled = busy
	_reveal(true)

func _quick_action() -> void:
	if _website:
		source_requested.emit(get_index())
	else:
		requested.emit(get_index())
