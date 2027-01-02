extends ColorRect

signal shortcuts_changed
signal level_changed(gain: float)
signal equalizer_changed(bass_db: int, mid_db: int, treble_db: int)
signal level_reset_requested
signal mute_requested
signal motion_changed(active: bool)
signal mascot_changed(active: bool)
signal size_requested(factor: float)
signal output_requested
signal offset_opened(panel: Control)
signal skins_requested
signal mount_requested(path: String)

const Motion := preload("res://components/motion/preference.gd")
const Profile := preload("res://app/shortcuts.gd")
const PageTurn := preload("res://components/transitions/page_turn.gd")
const Visuals := preload("res://app/play_visuals.gd")
const ValueField := preload("res://pages/settings/percentage.gd")
var shortcuts := Profile.new()
var visuals := Visuals.new()
var judgement_model: Node
var skin_library: Node
var osu_sync: Node
var preview := false
var tuning := preload("res://app/play_tuning.gd").new(false)
var _editor: Control
var editing_keys: bool:
	get: return is_instance_valid(_editor)
@onready var search: LineEdit = %Search
@onready var language: OptionButton = %LanguageChoice
@onready var display := $DisplaySettings
@onready var list := %Scroll
var _origin: Control
var _preview: Tween
var _closing := false
var _automatic_backend := ""

func _ready() -> void:
	$Drawer.shade_changed.connect(_shade)
	$Drawer.dismissed.connect(_finish)
	$Drawer.close_requested.connect(close)
	shortcuts.persist = not preview
	shortcuts.restore()
	%KeyRow.sync(shortcuts)
	%KeyRow.edit_requested.connect(func(id: String, index: int):
		_edit_keys()
		_editor.capture_binding(id, index)
	)
	%EditKeys.pressed.connect(_edit_keys)
	%PracticeSeven.pressed.connect(_practice_seven)
	%OsuSync.visible = OS.has_feature("windows")
	%OsuSync.pressed.connect(open_osu)
	%SyncOpen.pressed.connect(open_osu)
	if OS.has_feature("mobile"):
		%TestKeys.hide()
		%EditKeys.offset_right = 0
	else:
		%TestKeys.pressed.connect(_test_keys)
	%EditJudgement.pressed.connect(_edit_judgement)
	%EditHud.pressed.connect(_edit_hud)
	%EditOffset.pressed.connect(_edit_offset)
	list.register_reset(%OffsetRow, _reset_offset)
	list.register_reset(%HudRow, _edit_hud.bind(true))
	list.register_reset(%KeyRow, _edit_keys.bind(true))
	list.changed(%KeyRow, shortcuts.modified())
	for code in Language.OPTIONS:
		language.add_item(Language.OPTIONS[code])
	language.select(Language.OPTIONS.keys().find(Language.preference()))
	language.item_selected.connect(_change_language)
	_translate()
	%Close.pressed.connect(close)
	list.register_reset(%Volume, _reset_volume)
	list.register_reset(%ScaleRow, func(): %ScaleSlider.value = %ScaleSlider.baseline)
	list.register_reset(%LanguageRow, _restore_language)
	list.register_reset(%Motion, func(): %Motion.button_pressed = true)
	list.register_reset(%Storyboard, func(): %Storyboard.button_pressed = true)
	list.register_reset(%BackgroundVideo, func(): %BackgroundVideo.button_pressed = true)
	list.register_reset(%DimRow, func(): %DimSlider.value = Visuals.DEFAULT_DIM)
	%DimSlider.baseline = Visuals.DEFAULT_DIM
	%DimSlider.value_changed.connect(_visuals_changed)
	%Storyboard.toggled.connect(_visuals_changed)
	%BackgroundVideo.toggled.connect(_visuals_changed)
	list.register_reset(%Mascot, func(): %Mascot.button_pressed = true)
	list.register_reset(%Mute, mute_requested.emit)
	%WindowModeRow.bind(display)
	$PlayPreferences.bind()
	$PlayPreferences.equalizer_changed.connect(equalizer_changed.emit)
	list.register_reset(%FocusPause, func(): %FocusPause.button_pressed = false)
	%FocusPause.toggled.connect(_set_focus_pause)
	%Mascot.toggled.connect(func(enabled: bool): list.changed(%Mascot, not enabled))
	%ScaleSlider.value_changed.connect(_scale_changed)
	%ScaleSlider.drag_started.connect(_preview_size.bind(true))
	%ScaleSlider.drag_ended.connect(func(_changed: bool): _preview_size(false))
	%Gain.value_changed.connect(_volume)
	%Mute.pressed.connect(mute_requested.emit)
	%Motion.toggled.connect(_motion_toggled)
	%Mascot.toggled.connect(mascot_changed.emit)
	%Output.pressed.connect(output_requested.emit)
	%Skins.pressed.connect(skins_requested.emit)
	if OS.has_feature("mobile"):
		resized.connect(_safe_area)
		_safe_area()
	if visible:
		open(0.55, false, true, true, 0.68, 0.68, 0.55)

func _motion_toggled(enabled: bool) -> void:
	Motion.apply(self, enabled)
	list.changed(%Motion, not enabled)
	motion_changed.emit(enabled)
	if not enabled and not _closing:
		$Drawer.finish_reveal()

func drop_shortcuts(path: String) -> bool:
	if not editing_keys:
		return false
	if _editor.has_method("choose_source"):
		_editor.choose_source(path)
		return true
	if not _editor.has_method("read_profile"):
		return true
	if path.get_extension().to_lower() in ["cfg", "realm"]:
		_editor.read_profile(path)
	return true

func open_osu() -> void:
	if editing_keys or _closing or not OS.has_feature("windows"):
		return
	$Drawer.finish_reveal()
	_open_play_editor(load("res://pages/settings/osu_sync/panel.tscn").instantiate())
	_editor.closed.connect(func(mount: String) -> void:
		_close_play_editor(%OsuSync)
		if mount:
			hidden.connect(mount_requested.emit.bind(mount), CONNECT_ONE_SHOT | CONNECT_DEFERRED)
			close()
	)
	_editor.open(osu_sync, %Motion.button_pressed)

func synced() -> void:
	%KeyRow.sync(shortcuts)
	list.changed(%KeyRow, shortcuts.modified())
	$PlayPreferences.sync(tuning)
	%Storyboard.sync(visuals.storyboard)
	%BackgroundVideo.sync(visuals.video)
	%DimSlider.set_value_no_signal(visuals.dim)
	_show_visuals()
	_show_offsets()
	shortcuts_changed.emit()

func _practice_seven() -> void:
	_open_play_editor(load("res://pages/settings/mapping/practice.tscn").instantiate())
	_editor.closed.connect(_close_play_editor.bind(%PracticeSeven))
	_editor.open(shortcuts)

func _test_keys() -> void:
	var scene := load("res://pages/settings/key_test/key_test.tscn") as PackedScene
	var panel := scene.instantiate()
	panel.profile = shortcuts
	# The probe starts its session in _ready() only when already visible.
	_open_play_editor(panel, true)
	panel.closed.connect(_close_play_editor.bind(%TestKeys))

func _show_offsets() -> void:
	var hit := tuning.value("global")
	var visual := tuning.value("visual")
	%EditOffset.text = "%s ms   /   %s ms" % ["%+d" % hit if hit else "0", "%+d" % visual if visual else "0"]
	list.changed(%OffsetRow, hit != 0 or visual != 0)

func _reset_offset() -> void:
	if tuning.write({"global": 0, "visual": 0}, "") != OK:
		%EditOffset.text = "studio.save_error"
		return
	_show_offsets()

func _edit_offset() -> void:
	_open_play_editor(load("res://pages/play/offset/offset.tscn").instantiate())
	offset_opened.emit(_editor)
	_editor.dismissed.connect(func() -> void:
		_show_offsets()
		_close_play_editor(%EditOffset)
	)
	_editor.open(tuning, {}, %Motion.button_pressed)

func _edit_judgement() -> void:
	var panel := load("res://pages/play/judgement/judgement.tscn").instantiate() as Control
	panel.shared_model = judgement_model
	panel.preview = preview
	_open_play_editor(panel)
	_editor.closed.connect(_close_play_editor.bind(%EditJudgement).unbind(1))
	_editor.open_current(%Motion.button_pressed)

func bind_broadcast(output: Node) -> void:
	%BroadcastRow.bind(output, list)

func bind_discord(presence: Node) -> void:
	%DiscordRow.bind(presence, list)

func refresh_hud() -> void:
	list.changed(%HudRow, tuning.hud.modified())

func _edit_hud(reset := false) -> void:
	_open_play_editor(load("res://pages/play/hud/editor.tscn").instantiate())
	_editor.closed.connect(func() -> void:
		refresh_hud()
		_close_play_editor(%EditHud)
	)
	_editor.open(tuning, shortcuts, visuals, %Motion.button_pressed, {}, null, skin_library)
	if reset:
		_editor.reset_all()

func _open_play_editor(panel: Control, show_on_ready := false) -> void:
	PageTurn.section(self, %Motion.button_pressed, true)
	_editor = panel
	_editor.visible = show_on_ready
	$Drawer.process_mode = PROCESS_MODE_DISABLED
	$Drawer.hide()
	add_child(_editor)

func _close_play_editor(button: Button) -> void:
	PageTurn.section(self, %Motion.button_pressed, false)
	_editor.queue_free()
	_editor = null
	$Drawer.show()
	$Drawer.process_mode = PROCESS_MODE_INHERIT
	button.grab_focus()

func _edit_keys(reset := false) -> void:
	_editor = preload("res://pages/settings/shortcuts.tscn").instantiate()
	_editor.profile = shortcuts
	$Drawer.process_mode = PROCESS_MODE_DISABLED
	add_child(_editor)
	_editor.present($Drawer, %Motion.button_pressed)
	if reset:
		_editor.reset_keys()
	_editor.closed.connect(func() -> void:
		_editor = null
		$Drawer.show()
		$Drawer.process_mode = PROCESS_MODE_INHERIT
		%KeyRow.sync(shortcuts)
		list.changed(%KeyRow, shortcuts.modified())
		%EditKeys.grab_focus()
		shortcuts_changed.emit()
	)

func _reset_volume() -> void:
	if level_reset_requested.has_connections():
		level_reset_requested.emit()
	else:
		%Gain.value = %Gain.baseline

func _restore_language() -> void:
	language.select(0)
	_change_language(0)

func _change_language(index: int) -> void:
	var choice: String = Language.OPTIONS.keys()[index]
	if preview:
		TranslationServer.set_locale(Language.resolve(choice, OS.get_locale()))
	elif Language.choose(choice) != OK:
		language.select(Language.OPTIONS.keys().find(Language.preference()))
		push_warning(tr("settings.save_error"))
	list.changed(%LanguageRow, language.selected != 0)

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready():
		_translate()

func _translate() -> void:
	%WindowModeRow.sync()
	$PlayPreferences.refresh_modes()
	if _automatic_backend and not %Output.disabled:
		set_output_summary(_automatic_backend, 0)
	if not search.text.is_empty():
		list.refresh()

func set_refresh_rate(hz: float) -> void:
	$PlayPreferences.set_refresh_rate(hz)

func _safe_area() -> void:
	var safe := DisplayServer.get_display_safe_area()
	var screen := DisplayServer.screen_get_size()
	var scale_to_ui := size / Vector2(screen)
	$Drawer.inset = safe.position.x * scale_to_ui.x
	list.set_safe_margins(safe.position.y * scale_to_ui.y, (screen.y - safe.end.y) * scale_to_ui.y)

func open(gain: float, muted: bool, motion: bool, mascot: bool,
		mascot_size: float, default_size: float, default_gain: float) -> void:
	%Gain.baseline = default_gain * 100
	%ScaleSlider.baseline = default_size * 100
	%ScaleSlider.set_value_no_signal(round(mascot_size * 100))
	_show_scale(%ScaleSlider.value)
	list.changed(%LanguageRow, language.selected != 0)
	list.changed(%Motion, not motion)
	list.changed(%Mascot, not mascot)
	_origin = get_viewport().gui_get_focus_owner()
	if _origin:
		_origin.release_focus()
	Motion.apply(self, motion)
	%Motion.sync(motion)
	$PlayPreferences.sync(tuning)
	refresh_hud()
	%FocusPause.sync(tuning.pause_on_focus_loss)
	list.changed(%FocusPause, not OS.has_feature("mobile") and tuning.pause_on_focus_loss)
	%Storyboard.sync(visuals.storyboard)
	%BackgroundVideo.sync(visuals.video)
	_show_offsets()
	%DimSlider.set_value_no_signal(visuals.dim)
	_show_visuals()
	%Mascot.sync(mascot)
	%WindowModeRow.sync()
	set_level(gain, muted)
	_available(%Output, output_requested.has_connections())
	_available(%Skins, skins_requested.has_connections())
	_closing = false
	show()
	list.reset_for_open()
	if not OS.has_feature("mobile"):
		search.grab_focus()
	$Drawer.reveal(motion)

func _set_focus_pause(enabled: bool) -> void:
	if tuning.write({"pause_on_focus_loss": enabled}, "") != OK:
		%FocusPause.sync(tuning.pause_on_focus_loss)
		push_warning(tr("studio.save_error"))
	list.changed(%FocusPause, tuning.pause_on_focus_loss)

func _visuals_changed(_value: Variant) -> void:
	visuals.set_gameplay(%Storyboard.button_pressed, roundi(%DimSlider.value))
	visuals.set_video(%BackgroundVideo.button_pressed)
	_show_visuals()

func _show_visuals() -> void:
	%DimLevel.sync()
	list.changed(%DimRow, visuals.dim != Visuals.DEFAULT_DIM)
	list.changed(%Storyboard, not visuals.storyboard)
	list.changed(%BackgroundVideo, not visuals.video)

func _exit_tree() -> void:
	visuals.save()

func set_output_summary(backend: String, hz: int) -> void:
	_automatic_backend = backend if hz == 0 else ""
	%Output.text = "%s · %s" % [backend, tr("audio.match_device") if hz == 0 else "%d Hz" % hz]

func _available(button: Button, enabled: bool) -> void:
	button.disabled = not enabled
	if not enabled:
		button.text = "settings.unavailable"

func _show_scale(percent: float) -> void:
	%ScaleLevel.sync()
	list.changed(%ScaleRow, percent != %ScaleSlider.baseline)

func _scale_changed(percent: float) -> void:
	_show_scale(percent)
	size_requested.emit(percent / 100.0)

func _preview_size(active: bool) -> void:
	if _preview:
		_preview.kill()
	var target := 1.0 if active and %Mascot.button_pressed else 0.0
	if not %Motion.button_pressed or _closing:
		material.set_shader_parameter("preview", target)
		return
	_preview = create_tween().set_trans(Tween.TRANS_SINE)
	_preview.tween_property(material, "shader_parameter/preview", target, 0.15 if active else 0.26)

func set_level(gain: float, muted: bool) -> void:
	%Gain.set_value_no_signal(round(gain * 100))
	%Level.sync()
	%Mute.sync(muted or gain == 0)
	list.changed(%Mute, muted and gain > 0)
	list.changed(%Volume, %Gain.value != %Gain.baseline)

func _volume(percent: float) -> void:
	set_level(percent / 100.0, false)
	level_changed.emit(percent / 100.0)

func close() -> void:
	if not visible or _closing:
		return
	var focus := get_viewport().gui_get_focus_owner()
	if focus is LineEdit and is_ancestor_of(focus):
		focus.release_focus()
	visuals.save()
	_closing = true
	_preview_size(false)
	$Drawer.dismiss(%Motion.button_pressed)

func _shade(amount: float) -> void:
	# Fade the scene behind the drawer. The moving panels must stay opaque.
	self_modulate.a = amount

func _finish() -> void:
	hide()
	if get_tree().current_scene == self:
		get_tree().quit()
		return
	if is_instance_valid(_origin) and _origin.is_visible_in_tree():
		_origin.grab_focus()

func _gui_input(event: InputEvent) -> void:
	if editing_keys:
		return
	if (event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT) or event is InputEventScreenTouch:
		if event.pressed and not $Drawer.get_rect().has_point(event.position):
			close()
			accept_event()

func _input(event: InputEvent) -> void:
	if not editing_keys and is_visible_in_tree() and event is InputEventMouseButton and event.pressed and (
			event.button_index != MOUSE_BUTTON_LEFT and shortcuts.action(event, ["options", "nav_back"])):
		get_viewport().set_input_as_handled()
		close()
		return
	if editing_keys or not is_visible_in_tree() or not event is InputEventKey or not event.pressed:
		return
	if _closing:
		get_viewport().set_input_as_handled()
		return
	var focus := get_viewport().gui_get_focus_owner()
	if (focus == search and search.has_ime_text()) or language.get_popup().visible or %WindowModeRow.popup_open() or %FrameMode.get_popup().visible \
			or %ReplayFormat.get_popup().visible:
		return
	if Profile.settings_shortcut(event) or (event.get_modifiers_mask() != 0 and shortcuts.action(event, ["options"])):
		get_viewport().set_input_as_handled()
		if not event.echo:
			close()
		return
	if event.keycode == KEY_F11 and not OS.has_feature("mobile"):
		get_viewport().set_input_as_handled()
		if not event.echo:
			display.toggle_fullscreen()
		return
	if focus is ValueField or focus == %CustomFPS.get_line_edit():
		if event.keycode == KEY_ESCAPE:
			if focus is ValueField:
				focus.cancel()
			else:
				focus.text = str(roundi(%CustomFPS.value))
				focus.release_focus()
			get_viewport().set_input_as_handled()
			return
		if not event.ctrl_pressed:
			return
		if event.keycode in [KEY_1, KEY_2, KEY_3, KEY_4]:
			focus.release_focus()
	if event.keycode == KEY_ESCAPE:
		if not event.echo:
			if search.text.is_empty() and not %Edited.button_pressed:
				close()
			else:
				list.show_all()
	elif event.ctrl_pressed and event.keycode in [KEY_1, KEY_2, KEY_3, KEY_4]:
		search.grab_focus()
		list.navigate(event.keycode - KEY_1)
	elif event.keycode in [KEY_UP, KEY_DOWN] and not event.is_command_or_control_pressed() and not event.alt_pressed:
		if not list.move_focus(1 if event.keycode == KEY_DOWN else -1):
			return
	elif (event.keycode == KEY_SLASH and not search.has_focus()) or (event.ctrl_pressed and event.keycode == KEY_F):
		search.grab_focus()
		search.select_all()
	elif not search.has_focus() and not event.ctrl_pressed and not event.alt_pressed and event.unicode > 32:
		search.grab_focus()
		return
	else:
		return
	get_viewport().set_input_as_handled()
