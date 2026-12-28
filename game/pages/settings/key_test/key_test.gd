extends ColorRect

signal closed
const Profile := preload("res://app/shortcuts.gd")
const Tuning := preload("res://app/play_tuning.gd")
const Table := preload("res://pages/settings/key_test/key_table.gd")
const Mode := Table.Mode
const BMS_ID := 100
var profile: Profile
var _mode := Mode.FREE
var _keys := 4
var _active := false
const Reveal := preload("res://components/motion/reveal.gd")
@onready var _table_in := Reveal.new(%Table)
@onready var _travel_in := Reveal.new(%Hardware)
var _captions := PackedStringArray()
var _bindings := PackedInt32Array()

func _ready() -> void:
	if not profile:
		profile = Profile.new()
		profile.restore()
	%Table.bind($Probe)
	%Hardware.bind($Probe/Travel)
	%Hardware.advice.connect(func(message: String, warning: bool) -> void:
		%Hint.theme_type_variation = &"Warning" if warning else &"Caption"
		%Hint.display(message)
	)
	%Depth.visible = $Probe.FalchionConnected
	%Four.toggled.connect(func(on: bool) -> void:
		if on: _start(4)
	)
	%Seven.toggled.connect(func(on: bool) -> void:
		if on: _start(7)
	)
	%More.add_item("probe.more")
	%More.set_item_disabled(0, true)
	for width: int in Profile.WIDTHS:
		if width != 4 and width != 7:
			%More.add_item("%dK" % width, width)
	for width: int in Profile.BMS_WIDTHS:
		%More.add_item("BMS · %dK" % width, BMS_ID + width)
	%More.item_selected.connect(func(_index: int) -> void: _start(%More.get_selected_id() % BMS_ID))
	var modes := [%Free, %Rapid, %Steady, %Depth]
	for index in modes.size():
		modes[index].toggled.connect(_select.bind(modes[index], index))
	for ms in [50, 100, 200]:
		%Limit.add_item("%d ms" % ms, ms)
	%Limit.select(1)
	%Limit.item_selected.connect(func(_index: int) -> void: _start(_keys))
	%Gear.pressed.connect(func() -> void:
		if OS.shell_open("https://gearlink.asus.com/") != OK:
			%Status.text = "https://gearlink.asus.com/"
	)
	%Reset.pressed.connect(func() -> void: _start(_keys))
	%Done.pressed.connect(_close)
	$Probe.Summary.connect(_summary)
	$Probe.Results.connect(_results)
	$Probe.Interrupted.connect(_interrupt)
	visibility_changed.connect(_visibility_changed)
	if is_visible_in_tree():
		_start(_keys)

func _select(on: bool, button: Button, mode: Mode) -> void:
	button.theme_type_variation = &"Primary" if on else &"Link"
	if on:
		_mode = mode
		_start(_keys)

func _start(count: int) -> void:
	_keys = count
	if count == 4 or count == 7:
		%More.select(0)
	else:
		%Four.set_pressed_no_signal(false)
		%Seven.set_pressed_no_signal(false)
	%Four.theme_type_variation = &"Primary" if count == 4 else &"Link"
	%Seven.theme_type_variation = &"Primary" if count == 7 else &"Link"
	var mania: bool = %More.get_selected_id() < BMS_ID
	_bindings = profile.lanes(count, mania)
	_captions.clear()
	for i in count:
		_captions.append(profile.lane_caption(count, i, _bindings[i], mania))
	var travel := _mode == Mode.TRAVEL
	%Hardware.stop()
	%Hardware.visible = travel
	%Summary.visible = not travel
	%Table.visible = not travel
	(_travel_in if travel else _table_in).play(0.42, 0.14)
	_active = true
	%Threshold.visible = _mode == Mode.RAPID
	%Limit.visible = _mode == Mode.RAPID
	%Gear.visible = (_mode == Mode.RAPID or travel) and $Probe.FalchionConnected
	%Status.theme_type_variation = &"Caption"
	if travel:
		$Probe.Stop()
		%Guide.display("probe.depth_guide")
		%Status.text = "probe.hardware_info"
		%Hardware.begin(_bindings, true)
		return
	var raw := OS.has_feature("windows") and Tuning.new().value("raw") == 1
	$Probe.GapLimitMs = %Limit.get_selected_id()
	var mask: int = $Probe.BeginLayout(_bindings, raw, profile.center_alt(count), profile.additional(count, mania))
	%Table.configure(_mode, _captions, mask)
	%Max.text = "probe.peak" if _mode == Mode.FREE else "probe.completed"
	%Total.text = ["probe.total", "probe.repeats", "probe.chord"][_mode]
	%Hint.theme_type_variation = &"Caption"
	match _mode:
		Mode.FREE:
			%Guide.display("probe.guide")
			%Hint.display("probe.hint")
		Mode.RAPID:
			%Guide.display("probe.rt_guide", [$Probe.RepeatGoal])
			if %Gear.visible:
				%Hardware.begin(_bindings, false)
			else:
				%Hint.display("probe.enable", ["  ".join(_captions)])
		Mode.STEADY:
			%Guide.display("probe.hold_guide", [$Probe.HoldSeconds])
			%Hint.display("probe.hold_hint")
	_summary(0, 0, 0)
	_results(0, 0, 0, 0.0, -1, false)
	var all_raw := mask == (1 << count) - 1
	%Source.text = "Raw Input" if all_raw else ("Raw Input + Godot" if mask else "Godot")
	%Status.text = "probe.raw" if all_raw else "probe.fallback"
	if _mode == Mode.RAPID:
		%Status.text = "probe.rt_info" if all_raw else "probe.rt_fallback"
		if %Gear.visible and all_raw:
			%Status.text = "probe.driver"

func _summary(held: int, peak: int, count: int) -> void:
	%Held.text = "%d / %d" % [held, _keys]
	if _mode == Mode.FREE:
		%Peak.text = str(peak)
		%Count.text = str(count)

func _results(rapid: int, steady: int, repeats: int, chord_ms: float, dropped: int, complete: bool) -> void:
	if _mode == Mode.FREE:
		return
	%Peak.text = "%d / %d" % [rapid if _mode == Mode.RAPID else steady, _keys]
	if _mode == Mode.RAPID:
		%Count.text = str(repeats)
	else:
		%Count.text = "%.2f s" % (chord_ms / 1000)
		if complete:
			%Hint.theme_type_variation = &"Caption"
			%Hint.display("probe.stable", [$Probe.HoldSeconds])
		elif dropped >= 0:
			%Hint.theme_type_variation = &"Warning"
			%Hint.display("probe.dropped", [_captions[dropped]])
		else:
			%Hint.theme_type_variation = &"Caption"
			%Hint.display("probe.hold_hint")

func _interrupt() -> void:
	_active = false
	$Probe.Stop()
	%Hardware.stop()
	if %Gear.visible:
		%Hint.display("probe.paused")
	%Held.text = "—"
	%Source.text = "probe.paused"
	%Status.theme_type_variation = &"Warning"
	%Status.text = "probe.interrupted"
	%Table.release_keys()

func _visibility_changed() -> void:
	if not is_visible_in_tree() and _active:
		_interrupt()

func _notification(what: int) -> void:
	if what == NOTIFICATION_WM_WINDOW_FOCUS_OUT and _active:
		_interrupt()

func _input(event: InputEvent) -> void:
	if is_visible_in_tree() and event is InputEventKey and event.keycode == KEY_ESCAPE and event.pressed and not event.echo:
		get_viewport().set_input_as_handled()
		_close()
	elif _active and _mode == Mode.TRAVEL and event is InputEventKey and Profile.physical(event) in _bindings:
		get_viewport().set_input_as_handled()

func _close() -> void:
	hide()
	closed.emit()
