extends CanvasLayer
## Connect the shared display preferences, game activity and desktop shortcuts.

const Tuning := preload("res://app/play_tuning.gd")
const Pacing := preload("res://app/frame_pacing.gd")
const Profile := preload("res://app/shortcuts.gd")

var _tuning: Tuning
var _pacing: Pacing
var _drawer: Control
var _lanes := 0
@onready var _meter: Label = $Meter
@onready var _corner := Vector2(_meter.offset_right, _meter.offset_bottom)

func align_below(content: Control) -> void:
	var update := _place_meter.bind(content)
	content.visibility_changed.connect(update)
	content.item_rect_changed.connect(update)
	content.tree_exiting.connect(_place_meter, CONNECT_ONE_SHOT)
	update.call()

func _place_meter(content: Control = null) -> void:
	if not is_inside_tree():
		return
	var end := get_viewport().get_visible_rect().size + _corner
	if content and content.is_visible_in_tree():
		# Use the narrow gap between the song list and the launch button.
		end = content.get_global_rect().end + Vector2(_corner.x, _meter.size.y)
	_meter.position = end - _meter.size

func bind(tuning: Tuning, pacing: Pacing, drawer: Control) -> void:
	_tuning = tuning
	_pacing = pacing
	_drawer = drawer
	_tuning.frame_preferences_changed.connect(_sync)
	_drawer.display.desktop_changed.connect(_pacing.desktop_changed)
	_pacing.refresh_changed.connect(_drawer.set_refresh_rate)
	_pacing.target_changed.connect($Meter.set_target)
	$Meter.set_target(_pacing.target_fps)
	_sync()
	set_process_input(not OS.has_feature("mobile"))

func _sync() -> void:
	_pacing.set_mode(_tuning.value("frame_mode"), _tuning.value("custom_fps"))
	$Meter.set_enabled(_tuning.value("fps_counter") == 1)

func round_activity(playing: bool, manual_lanes: int) -> void:
	_lanes = manual_lanes if playing else 0
	_pacing.round_activity(playing, _lanes > 0)
	if not playing:
		_flush()

func _input(event: InputEvent) -> void:
	if not event is InputEventKey or not event.pressed or event.get_modifiers_mask() != KEY_MASK_CTRL:
		return
	var code := Profile.physical(event)
	if code not in [KEY_F7, KEY_F11] or not _tuning or _drawer.editing_keys:
		return
	# Raw Input and Godot must agree when a function key is bound to a lane.
	if _lanes and (code in _drawer.shortcuts.bound_keys(_lanes) or code in _drawer.shortcuts.bound_keys(_lanes, true)):
		return
	get_viewport().set_input_as_handled()
	if event.echo:
		return
	if code == KEY_F11:
		if _tuning.frame_shortcut("fps_counter", 1 - _tuning.value("fps_counter"), _pacing.playing) != OK:
			$Notice.post("studio.save_error", [], $Notice.Kind.ERROR, 4.0)
		return
	var modes := Pacing.OPTIONS.keys()
	var mode: int = modes[(modes.find(_tuning.value("frame_mode")) + 1) % modes.size()]
	if _tuning.frame_shortcut("frame_mode", mode, _pacing.playing) != OK:
		$Notice.post("studio.save_error", [], $Notice.Kind.ERROR, 4.0)
		return
	var caption := Pacing.caption(mode, _pacing.current_rate(),
		_tuning.value("custom_fps"), not _pacing.playing or _lanes > 0)
	$Notice.post("%s   %s", [&"studio.fps", caption], $Notice.Kind.INFO, 1.5)

func _flush() -> void:
	if _tuning and _tuning.flush_frames() != OK:
		push_warning(tr("studio.save_error"))

func _exit_tree() -> void:
	_flush()
