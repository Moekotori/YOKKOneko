extends Node
## Connect the drawer's gameplay controls to the same preferences used at launch.
signal equalizer_changed(bass_db: int, mid_db: int, treble_db: int)
const Tuning := preload("res://app/play_tuning.gd")
const Pacing := preload("res://app/frame_pacing.gd")
var _tuning: Tuning
@onready var _levels := {"music": %PlayMusic, "hits": %PlayHits, "line": %HitLine, "width": %LaneWidth,
	"eq_bass": %EqBass, "eq_mid": %EqMid, "eq_treble": %EqTreble}
@onready var _switches := {"fps_counter": %FpsCounter, "timing": %Timing, "race": %Race,
	"preplay_prompt": %PreplayPrompt}
@onready var _mode: OptionButton = %FrameMode
@onready var _fps: SpinBox = %CustomFPS

func bind() -> void:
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
		if key == "line" or key.begins_with("eq_"):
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
	for key: String in _switches:
		_sync_toggle(key)
	refresh_modes()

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
		if key.begins_with("eq_"):
			_publish_equalizer()
	else:
		_commit_level(key)

func _commit_level(key: String) -> void:
	var value := roundi(_levels[key].get_node("Slider").value)
	if _tuning.value(key) != value:
		_save({key: value})
	_sync_level(key)
	if key.begins_with("eq_"):
		_publish_equalizer()

func _publish_equalizer() -> void:
	equalizer_changed.emit(roundi(%EqBass.get_node("Slider").value),
		roundi(%EqMid.get_node("Slider").value), roundi(%EqTreble.get_node("Slider").value))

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
	var hz := Pacing.screen_rate(get_window())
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
