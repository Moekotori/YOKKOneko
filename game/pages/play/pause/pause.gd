extends Control

signal resume_requested
signal retry_requested
signal leave_requested
signal replay_speed_requested
signal offset_requested
signal preparation_changed(milliseconds: int)
signal mix_changed(music: int, hits: int)
signal actions_hidden

const Profile := preload("res://app/shortcuts.gd")
const PageTurn := preload("res://components/transitions/page_turn.gd")
const Tuning := preload("res://app/play_tuning.gd")

var visuals := preload("res://app/play_visuals.gd").new()
var volume := preload("res://app/play_volume.gd").new()
var tuning: Tuning
var editing_hud: bool:
	get: return is_instance_valid(_hud_editor)
var _hud_editor: Control
var _skin_library: Node
var _round_source: Node
var _chart: Dictionary
var _keys: RefCounted
@onready var speed := %Speed
@onready var skin_picker := %SkinPicker
var _replay := false
var _allow_offset := false
var _motion := true

func _ready() -> void:
	%Body.hidden.connect(actions_hidden.emit)
	%Continue.pressed.connect(resume_requested.emit)
	%Retry.pressed.connect(retry_requested.emit)
	%Return.pressed.connect(leave_requested.emit)
	%Options.pressed.connect(func() -> void:
		if _replay:
			replay_speed_requested.emit()
		else:
			PageTurn.dissolve(self, _motion)
			%Body.hide()
			skin_picker.open(_motion)
	)
	skin_picker.closed.connect(%Body.show)
	%Dim.changed.connect(_change_dim)
	%CountIn.selected.connect(preparation_changed.emit)
	%Mixer.mix_changed.connect(mix_changed.emit)
	%Offset.pressed.connect(offset_requested.emit)
	%EditHud.pressed.connect(_edit_hud)
	%Tune.toggled.connect(_adjustments)
	%Close.pressed.connect(close_adjustments)

func _adjustments(open: bool) -> void:
	%SpeedHint.clear()
	%Dock.display(open, _motion)
	if not open and %Tune.has_focus():
		%Tune.release_focus()

func close_adjustments() -> bool:
	if not %Tune.button_pressed:
		return false
	%Tune.button_pressed = false
	return true

func show_speed() -> void:
	if not %Tune.button_pressed:
		%SpeedHint.present(speed.caption(), _motion)

func navigate(event: InputEventKey) -> bool:
	if not %Body.is_visible_in_tree() or not can_process():
		return false
	var focus := get_viewport().gui_get_focus_owner()
	# Left/right keep adjusting the slider. Up/down return to the action list.
	if event.pressed and event.get_modifiers_mask() == 0 and event.keycode in [KEY_UP, KEY_DOWN] \
			and (focus is HSlider or focus is BaseButton) and %Body.is_ancestor_of(focus) \
			and not %Actions.is_ancestor_of(focus):
		focus.release_focus()
	return %Actions.navigate(event)

func bind_skins(library: Node, picker: Node, round_source: Node) -> void:
	_skin_library = library
	_round_source = round_source
	skin_picker.bind(picker, library)

func _edit_hud() -> void:
	if editing_hud:
		return
	var return_focus: bool = %EditHud.has_focus(true)
	if not tuning:
		tuning = Tuning.new(false)
	if not _keys:
		_keys = Profile.new()
	_hud_editor = load("res://pages/play/hud/editor.tscn").instantiate()
	_hud_editor.hide()
	add_child(_hud_editor)
	PageTurn.dissolve(self, _motion)
	%Body.hide()
	_hud_editor.closed.connect(func() -> void:
		_hud_editor.queue_free()
		_hud_editor = null
		%Body.show()
		if return_focus:
			%EditHud.grab_focus()
	)
	_hud_editor.open(tuning, _keys, visuals, _motion, _chart, $Backdrop.texture, _skin_library, _round_source)

func fit_safe_area(first: Vector2, last: Vector2) -> void:
	$Safe.offset_left = first.x
	$Safe.offset_top = first.y
	$Safe.offset_right = -last.x
	$Safe.offset_bottom = -last.y

func set_cover(texture: Texture2D, arriving := true) -> void:
	$Backdrop.texture = texture
	%Dim.set_cover(texture)
	$Scrim.present(texture, arriving and _motion)

func _change_dim(percent: int) -> void:
	visuals.set_gameplay(visuals.storyboard, percent)

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready() and _keys:
		bind_keys(_keys)

func bind_keys(profile: RefCounted) -> void:
	_keys = profile
	var modifier := "Cmd" if OS.has_feature("macos") else "Ctrl"
	var retry: String = profile.label("retry")
	if retry == Profile.caption(KEY_QUOTELEFT):
		retry = tr("play.backtick")
	%Continue.key = profile.label("pause")
	%Retry.key = tr("play.hold_key") % retry
	%Retry.tooltip_text = tr("play.hold_key") % (modifier + "+R")
	%Return.key = tr("play.hold_key") % (modifier + "+" + tr("play.backtick"))
	%Offset.tooltip_text = tr("offset.hint") % profile.label("offset")
	speed.bind_keys(profile)

func set_timing_offset(enabled: bool, ms: int) -> void:
	_allow_offset = enabled
	%Offset.visible = enabled and not _replay
	%Offset/Value.text = (("%+d" % ms) if ms else "0") + " ms"
	%Offset.accessibility_description = %Offset/Value.text

func present(snapshot: Dictionary, cover: Texture2D, preparation_ms: int,
		message: String, motion: bool) -> void:
	preload("res://components/motion/preference.gd").apply(self, motion)
	_motion = motion
	set_cover(cover, false)
	%Tune.set_pressed_no_signal(false)
	%Dock.display(false, false)
	_chart = {"keys": snapshot.keys, "title": snapshot.title, "version": snapshot.version}
	%Jacket.present(snapshot)
	_replay = snapshot.watch
	%Preparation.visible = not _replay
	%Offset.visible = _allow_offset and not _replay
	%Options.caption = "studio.speed" if _replay else "play.skin"
	%Dim.display(visuals.dim)
	%Mixer.display(volume, tuning, motion)
	%CountIn.display(preparation_ms)
	%Advice.present(snapshot, _keys, message)
	var limit: int = snapshot.get("pauses_left", -1)
	%Limit.visible = limit >= 0 and not _replay
	if %Limit.visible:
		%Limit.display("play.pauses_left", [limit])
	$Scrim.material.set_shader_parameter("advice", float(%Limit.visible or %Hint.visible))
	for action in [%Continue, %Retry, %Return, %Options]:
		action.motion = motion
		action.queue_redraw()
	show()
	$Entrance.reveal(motion)

func save_failed(previous_ms: int) -> void:
	%CountIn.display(previous_ms)
	%Mixer.display(volume, tuning, _motion)
	%Advice.warn("studio.save_error")
	$Scrim.material.set_shader_parameter("advice", 1.0)

func dismiss() -> void:
	%SpeedHint.clear()
	if editing_hud:
		_hud_editor.close()
	hide()
	set_cover(null)
