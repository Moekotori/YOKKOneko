extends Control
## Keep both ends of the footer attached to the screen and fit the preview between them.

signal clear_mods_requested
signal shuffle_requested(undo: bool)

const UI := preload("res://pages/song_select/palette.gd")
const ButtonFace := preload("res://pages/song_select/footer_button.gd")
const Profile := preload("res://app/shortcuts.gd")
var _first := Vector2.ZERO
var _last := Vector2.ZERO
var _speed_hint: Tween
var _rewind := false
var _mod_details := ""

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready() and $Mods.active:
		$Mods.tooltip_text = _mod_details + "\n" + tr("select.clear_mods")

func _ready() -> void:
	$Mods.gui_input.connect(_mods_input)
	$Shuffle.gui_input.connect(_shuffle_input)
	$Shuffle.pressed.connect(func() -> void: shuffle_requested.emit(_rewind))
	$NSV.resized.connect(_fit)
	resized.connect(_fit)
	_fit()

func _mods_input(event: InputEvent) -> void:
	if event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_RIGHT \
			and event.pressed and not event.canceled and not $Mods.disabled and $Mods.active:
		$Mods.accept_event()
		clear_mods_requested.emit()

func _shuffle_input(event: InputEvent) -> void:
	# BaseButton owns click cancellation, including releasing outside the button.
	if event is InputEventMouseButton and event.button_index in [MOUSE_BUTTON_LEFT, MOUSE_BUTTON_RIGHT]:
		_rewind = event.button_index == MOUSE_BUTTON_RIGHT or event.shift_pressed

func _fit() -> void:
	# Shorten the waveform before giving up space for the rule name or the buttons.
	var shift := maxf(0.0, $NSV.offset_right + 182.0 - size.x * 0.5)
	$Shuffle.offset_left = shift - 178.0
	$Shuffle.offset_right = shift - 116.0
	$Player.offset_left = shift - 99.0
	$Player.offset_right = minf($Start.offset_left - 17.0, $Player.offset_left + 840.0 - size.x * 0.5)
	queue_redraw()

func extend_background(first: Vector2, last: Vector2) -> void:
	_first = first
	_last = last
	queue_redraw()

func _draw() -> void:
	var h := size.y + _last.y
	var left := -_first.x
	var right := size.x + _last.x
	var origin := Vector2(left, 0)
	var end := Vector2(right, 0)
	draw_polygon(PackedVector2Array([origin, end, Vector2(right, h), Vector2(left, h)]),
		PackedColorArray([Color("1d1c35fa"), Color("191a33fa"), Color("0e1024fa"), Color("101125fa")]))
	var edge: float = $NSV.offset_right
	var seam := Vector2(edge - h * ButtonFace.SLOPE, h)
	draw_polygon(PackedVector2Array([origin, Vector2(edge, 0), seam, Vector2(left, h)]),
		PackedColorArray([Color("3e2d4a"), Color("292b49"), Color("1b1d36"), Color("22203c")]))
	draw_line(Vector2(edge, 0), seam, Color("cbcaff2b"), 1.0, true)
	for x in [$Mods.offset_right, $Speed.offset_right, $Judgement.offset_right]:
		_divider(x)
	if $NSV.size.x > 0:
		_divider($Skins.offset_right, smoothstep(0.0, 90.0, $NSV.size.x))
	draw_line(origin, end, Color("dfdcff4d"), 1.5)

func _divider(x: float, opacity := 1.0) -> void:
	var direction := Vector2(-ButtonFace.SLOPE, 1)
	var center := Vector2(x, 0) + direction * size.y * 0.5
	var stroke := direction * 23
	var bright := Color(Color("e1e2ff"), 0.36 * opacity)
	var fade := Color(bright, 0.0)
	draw_polyline_colors(PackedVector2Array([center - stroke, center, center + stroke]),
		PackedColorArray([fade, bright, fade]), 1.6, true)

func set_judgement_caption(caption: String) -> void:
	$Judgement.set_caption(caption if caption != "Neko" else "keys.judgement")

func show_mods(data: Dictionary, profile: Profile) -> void:
	$NSV.set_enabled_state("constant-speed" in data.get("keys", []))
	$Speed.set_caption(UI.adjustment_value(data.rate) + "×")
	$Codes.text = _compact_codes(data.codes)
	$Mods.show_codes($Codes)
	_mod_details = data.details if data.codes else ""
	$Mods.tooltip_text = (_mod_details + "\n" + tr("select.clear_mods")) if data.codes else tr("select.mods") % profile.label("mods")

func _compact_codes(codes: String) -> String:
	var items := codes.split(" ", false)
	var label := " ".join(items)
	var font: Font = $Codes.get_theme_font("font")
	var pixels: int = $Codes.get_theme_font_size("font_size")
	var shown := items.size()
	while shown > 1 and font.get_string_size(label, HORIZONTAL_ALIGNMENT_LEFT, -1, pixels).x > $Codes.size.x:
		shown -= 1
		label = " ".join(items.slice(0, shown)) + " +%d" % (items.size() - shown)
	return label

func set_speed_open(open: bool) -> void:
	$Speed.active = open
	if open:
		$Speed/Hint.hide()

func flash_speed(caption: String, motion: bool) -> void:
	var hint := $Speed/Hint
	if _speed_hint:
		_speed_hint.kill()
	hint.text = caption
	hint.modulate.a = 1.0
	hint.show()
	_speed_hint = create_tween()
	_speed_hint.tween_interval(1.0)
	if motion:
		_speed_hint.tween_property(hint, "modulate:a", 0.0, 0.16)
	_speed_hint.tween_callback(hint.hide)
