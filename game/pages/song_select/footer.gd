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
	var shift := maxf(0.0, $Skins.offset_right + 182.0 - size.x * 0.5)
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
	draw_rect(Rect2(-_first.x, 0, size.x + _first.x + _last.x, h), Color("101126f5"))
	var edge: float = $Skins.offset_right
	draw_colored_polygon(PackedVector2Array([Vector2(-_first.x, 0), Vector2(edge, 0),
		Vector2(edge - h * ButtonFace.SLOPE, h), Vector2(-_first.x, h)]), Color("8680be1e"))
	for x in [$Mods.offset_right, $Speed.offset_right, $Judgement.offset_right]:
		draw_line(Vector2(x - 24 * ButtonFace.SLOPE, 24), Vector2(x - 66 * ButtonFace.SLOPE, 66), Color("dbdbfc38"), 1.2, true)
	draw_line(Vector2(-_first.x, 0), Vector2(size.x + _last.x, 0), Color("c6c6fd24"), 1.0)

func set_judgement_caption(caption: String) -> void:
	$Judgement.set_caption(caption if caption != "Neko" else "keys.judgement")

func show_mods(data: Dictionary, profile: Profile) -> void:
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
