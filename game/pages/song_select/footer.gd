extends Control
## Keep both ends of the footer attached to the screen and fit the preview between them.

signal clear_mods_requested

const MAX_WAVE := 360.0
const CLOCK_WIDTH := 136.0
const CLOCK_GAP := 14.0
const UI := preload("res://pages/song_select/palette.gd")
const BarButton := preload("res://pages/song_select/bar_button.gd")
const Profile := preload("res://app/shortcuts.gd")
var _first := Vector2.ZERO
var _last := Vector2.ZERO
var _speed_hint: Tween
var _mod_details := ""

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready() and $Mods.active:
		$Mods.tooltip_text = _mod_details + "\n" + tr("select.clear_mods")

func _ready() -> void:
	$Mods.gui_input.connect(_mods_input)
	$NSV.resized.connect(_fit)
	resized.connect(_fit)
	_fit()

func _mods_input(event: InputEvent) -> void:
	if event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_RIGHT \
			and event.pressed and not event.canceled and not $Mods.disabled and $Mods.active:
		$Mods.accept_event()
		clear_mods_requested.emit()

func _fit() -> void:
	# Keep the whole preview centered until the left tools need the space.
	var span := MAX_WAVE + CLOCK_GAP + CLOCK_WIDTH
	$Player.offset_left = maxf($NSV.offset_right + 20, roundf((size.x - span) * 0.5))
	$Player.offset_right = $Start.offset_left - 10
	var room: float = $Player.size.x + $Player/Practice.offset_left
	var stack := room < CLOCK_WIDTH + CLOCK_GAP + 120
	var wave_width := minf(MAX_WAVE, room if stack else room - CLOCK_WIDTH - CLOCK_GAP)
	var rail_end: float = wave_width - $Player.size.x
	$Player/Seek.offset_right = rail_end
	$Player/Outgoing.offset_right = rail_end
	var clock_end := -12.0 if stack else rail_end + CLOCK_GAP + CLOCK_WIDTH
	for clock: Control in [$Player/Stamp, $Player/Listen]:
		clock.offset_left = clock_end - CLOCK_WIDTH
		clock.offset_right = clock_end
		clock.offset_bottom = -37 if stack else 0
	$Player/Practice.offset_top = 34 if stack else 0
	queue_redraw()

func extend_background(first: Vector2, last: Vector2) -> void:
	_first = first
	_last = last
	queue_redraw()

func _draw() -> void:
	var rect := Rect2(-_first.x, 0, size.x + _first.x + _last.x, size.y + _last.y)
	draw_rect(rect, BarButton.BASE)
	for x in [$Back.offset_right, $Start.position.x - 1]:
		draw_line(Vector2(x, 24), Vector2(x, size.y - 24), BarButton.DIVIDER)

func set_judgement_caption(caption: String) -> void:
	$Judgement.set_caption(caption if caption != "YOKKO" else "keys.judgement")

func show_mods(data: Dictionary, profile: Profile) -> void:
	$NSV.set_enabled_state("constant-speed" in data.get("keys", []))
	$Speed.set_caption(UI.adjustment_value(data.rate) + "×")
	$Mods.active = not data.codes.is_empty()
	$Mods.set_caption(_compact_codes(data.codes) if $Mods.active else "keys.mods")
	_mod_details = data.details if data.codes else ""
	$Mods.tooltip_text = (_mod_details + "\n" + tr("select.clear_mods")) if data.codes else tr("select.mods") % profile.label("mods")

func _compact_codes(codes: String) -> String:
	var items := codes.split(" ", false)
	var label := " ".join(items)
	var available: float = $Mods.size.x - $Mods.pixels - BarButton.GAP - 12
	var shown := items.size()
	while shown > 1 and BarButton.TYPE.get_string_size(label, HORIZONTAL_ALIGNMENT_LEFT, -1, $Mods.font_size).x > available:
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
