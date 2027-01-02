extends Node
## Connect the drawer's gameplay controls to the same preferences used at launch.
signal equalizer_changed(bass_db: int, mid_db: int, treble_db: int)
const Tuning := preload("res://app/play_tuning.gd")
const EQ_KEYS := ["eq_bass", "eq_mid", "eq_treble"]
const Pacing := preload("res://app/frame_pacing.gd")
var _tuning: Tuning
var _refresh := 60.0
@onready var _levels := {"music": %PlayMusic, "hits": %PlayHits, "line": %HitLine, "width": %LaneWidth,
	"eq_bass": %EqBass, "eq_mid": %EqMid, "eq_treble": %EqTreble}
@onready var _switches := {"fps_counter": %FpsCounter, "timing": %Timing, "race": %Race,
	"preplay_prompt": %PreplayPrompt}
@onready var _mode: OptionButton = %FrameMode
@onready var _fps: SpinBox = %CustomFPS

func bind() -> void:
	for caption in ["settings.replay_original", "YOKKO (.ynr)", "osu!mania (.osr)", "Quaver (.qr)",
			"Malody Key (.mr)", "Etterna (InputData v3)"]:
		%ReplayFormat.add_item(caption)
	%ReplayFormat.item_selected.connect(_set_replay_format)
	%Scroll.register_reset(%ReplayFormatRow, _set_replay_format.bind(0))
	%Equalizer.bind_reset(_reset_equalizer)
	var captions := {"music": "studio.music", "hits": "studio.hits", "line": "studio.line", "width": "studio.width",
		"eq_bass": "audio.eq_bass", "eq_mid": "audio.eq_mid", "eq_treble": "audio.eq_treble"}
	for key: String in _levels:
		var row: Control = _levels[key]
		var slider := row.get_node("Slider")
		var field := row.get_node("Value")
		row.get_node("Label").text = captions[key]
		field.accessibility_name = captions[key]
		slider.accessibility_name = captions[key]
		slider.bind_motion(%Motion)
		slider.min_value = Tuning.LIMITS[key][0]
		slider.max_value = Tuning.LIMITS[key][1]
		slider.baseline = Tuning.LIMITS[key][2]
		if key == "line" or key in EQ_KEYS:
			slider.suffix = "" if key == "line" else " dB"
			field.virtual_keyboard_type = LineEdit.KEYBOARD_TYPE_NUMBER
		slider.value_changed.connect(_level_changed.bind(key))
		slider.drag_ended.connect(_commit_level.bind(key).unbind(1))
		%Scroll.register_reset(row, _reset.bind(key))
	if OS.has_feature("windows"):
		_switches.raw = %RawInput
	for key: String in _switches:
		_switches[key].toggled.connect(_toggle.bind(key))
		%Scroll.register_reset(_switches[key], _reset.bind(key))
	if not OS.has_feature("mobile"):
		_fps.min_value = Tuning.LIMITS.custom_fps[0]
		_fps.max_value = Tuning.LIMITS.custom_fps[1]
		_fps.get_line_edit().theme_type_variation = &"Value"
		_fps.get_line_edit().select_all_on_focus = true
		_fps.value_changed.connect(func(value: float): _save_frames({"custom_fps": roundi(value)}))
		_mode.item_selected.connect(func(index: int): _save_frames({"frame_mode": _mode.get_item_id(index)}))
		_mode.get_popup().about_to_popup.connect(_refresh_targets)
		%Scroll.register_reset(%FrameRow, _save_frames.bind({
			"frame_mode": Tuning.LIMITS.frame_mode[2], "custom_fps": Tuning.LIMITS.custom_fps[2]}))

func sync(tuning: Tuning) -> void:
	if _tuning != tuning:
		if _tuning:
			_tuning.frame_preferences_changed.disconnect(_frames_changed)
		_tuning = tuning
		_tuning.frame_preferences_changed.connect(_frames_changed)
	for key: String in _levels:
		_sync_level(key)
	_update_equalizer(false)
	_sync_replay_format()
	for key: String in _switches:
		_sync_toggle(key)
	refresh_modes()

func _set_replay_format(index: int) -> void:
	_save({"replay_format": index})
	_sync_replay_format()

func _sync_replay_format() -> void:
	var index := _tuning.value("replay_format")
	%ReplayFormat.select(index)
	%Scroll.changed(%ReplayFormatRow, index != 0)

func _save(values: Dictionary) -> void:
	if _tuning.write(values, "") != OK:
		push_warning(tr("studio.save_error"))

func _reset(key: String) -> void:
	if key in _levels:
		_levels[key].get_node("Slider").value = Tuning.LIMITS[key][2]
	else:
		_save({key: Tuning.LIMITS[key][2]})
		_sync_toggle(key)

func _sync_level(key: String) -> void:
	var row: Control = _levels[key]
	var value := _tuning.value(key)
	row.get_node("Slider").set_value_no_signal(value)
	row.get_node("Value").sync()
	%Scroll.changed(row, value != Tuning.LIMITS[key][2])

func _level_changed(_value: float, key: String) -> void:
	var row: Control = _levels[key]
	if row.get_node("Slider").dragging:
		row.get_node("Value").sync()
		if key in EQ_KEYS:
			_update_equalizer(true)
	else:
		_commit_level(key)

func _commit_level(key: String) -> void:
	var value := roundi(_levels[key].get_node("Slider").value)
	if _tuning.value(key) != value:
		_save({key: value})
	_sync_level(key)
	if key in EQ_KEYS:
		_update_equalizer(true)

func _reset_equalizer() -> void:
	var defaults := {}
	for key: String in EQ_KEYS:
		defaults[key] = Tuning.LIMITS[key][2]
	_save(defaults)
	for key: String in EQ_KEYS:
		_sync_level(key)
	_update_equalizer(true)

func _update_equalizer(publish: bool) -> void:
	var bass := roundi(%EqBass.get_node("Slider").value)
	var mid := roundi(%EqMid.get_node("Slider").value)
	var treble := roundi(%EqTreble.get_node("Slider").value)
	%Equalizer.sync(bass, mid, treble)
	if publish:
		equalizer_changed.emit(bass, mid, treble)

func _toggle(enabled: bool, key: String) -> void:
	_save({key: int(enabled)})
	_sync_toggle(key)

func _sync_toggle(key: String) -> void:
	var value := _tuning.value(key)
	_switches[key].sync(value == 1)
	%Scroll.changed(_switches[key], value != Tuning.LIMITS[key][2])

func refresh_modes() -> void:
	if not _tuning or OS.has_feature("mobile"):
		return
	_mode.clear()
	for mode: int in Pacing.OPTIONS:
		_mode.add_item("", mode)
	_refresh_targets()
	_sync_frames()

func _refresh_targets() -> void:
	set_refresh_rate(Pacing.screen_rate(get_window(), _refresh))

func set_refresh_rate(hz: float) -> void:
	_refresh = hz
	for index in _mode.item_count:
		_mode.set_item_text(index, Pacing.caption(_mode.get_item_id(index), hz))
	_mode.tooltip_text = "%d Hz\tCtrl+F7" % roundi(hz)

func _frames_changed() -> void:
	if not %Scroll.is_visible_in_tree():
		return
	if not OS.has_feature("mobile"):
		_sync_frames()
	_sync_toggle("fps_counter")

func _save_frames(values: Dictionary) -> void:
	_save(values)
	_sync_frames()

func _sync_frames() -> void:
	var mode := _tuning.value("frame_mode")
	_mode.select(_mode.get_item_index(mode))
	_fps.set_value_no_signal(_tuning.value("custom_fps"))
	_fps.visible = mode == Pacing.Mode.CUSTOM
	_mode.offset_right = -158 if _fps.visible else 0
	%Scroll.changed(%FrameRow, mode != Tuning.LIMITS.frame_mode[2] or _fps.value != Tuning.LIMITS.custom_fps[2])
