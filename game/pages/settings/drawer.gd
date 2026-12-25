extends ColorRect

signal shortcuts_changed
signal level_changed(gain: float)
signal level_reset_requested
signal mute_requested
signal fullscreen_requested
signal motion_changed(active: bool)
signal mascot_changed(active: bool)
signal size_requested(factor: float)
signal song_requested(direction: int)
signal seek_requested(fraction: float)
signal playback_requested
signal output_requested
signal skins_requested
signal backdrop_changed(amount: float)

const Profile := preload("res://app/shortcuts.gd")
var shortcuts := Profile.new()
var _editor: Control
var editing_keys: bool:
	get: return is_instance_valid(_editor)
@onready var search: LineEdit = %Search
@onready var language: OptionButton = %LanguageChoice
@onready var list := %Scroll
var _origin: Control
var _preview: Tween
var _closing := false

func _ready() -> void:
	$Drawer.shade_changed.connect(_shade)
	$Drawer.dismissed.connect(_finish)
	shortcuts.restore()
	%EditKeys.pressed.connect(_edit_keys)
	%EditJudgement.pressed.connect(_edit_judgement)
	list.register_reset(%KeyRow, _edit_keys.bind(true))
	list.changed(%KeyRow, shortcuts.values != Profile.DEFAULTS)
	for code in Language.OPTIONS:
		language.add_item(Language.OPTIONS[code])
	language.select(Language.OPTIONS.keys().find(Language.preference()))
	language.item_selected.connect(_change_language)
	_translate()
	%Back.pressed.connect(close)
	list.register_reset(%Volume, _reset_volume)
	list.register_reset(%ScaleRow, func(): %ScaleSlider.value = %ScaleSlider.baseline)
	list.register_reset(%LanguageRow, _restore_language)
	list.register_reset(%Motion, func(): %Motion.button_pressed = true)
	list.register_reset(%Mascot, func(): %Mascot.button_pressed = true)
	list.register_reset(%Mute, mute_requested.emit)
	list.register_reset(%Fullscreen, fullscreen_requested.emit)
	%Motion.toggled.connect(func(enabled: bool): list.changed(%Motion, not enabled))
	%Mascot.toggled.connect(func(enabled: bool): list.changed(%Mascot, not enabled))
	%ScaleSlider.value_changed.connect(_scale_changed)
	%ScaleSlider.drag_started.connect(_preview_size.bind(true))
	%ScaleSlider.drag_ended.connect(func(_changed: bool): _preview_size(false))
	%Wave.seek_requested.connect(seek_requested.emit)
	%Previous.pressed.connect(song_requested.emit.bind(-1))
	%Next.pressed.connect(song_requested.emit.bind(1))
	%Gain.value_changed.connect(_volume)
	%Mute.pressed.connect(mute_requested.emit)
	%Motion.toggled.connect(motion_changed.emit)
	%Mascot.toggled.connect(mascot_changed.emit)
	%Fullscreen.pressed.connect(fullscreen_requested.emit)
	%Output.pressed.connect(output_requested.emit)
	%Skins.pressed.connect(skins_requested.emit)
	%Play.pressed.connect(playback_requested.emit)
	%Masthead.pressed.connect(playback_requested.emit)
	%Motion.toggled.connect(%Masthead.set_motion)
	%Motion.toggled.connect(func(enabled: bool):
		if not enabled and not _closing:
			$Drawer.finish_reveal()
	)
	if OS.has_feature("mobile"):
		%Back/Shortcut.hide()
		resized.connect(_safe_area)
		_safe_area()
	if visible:
		open(0.55, false, true, true, false, 0.68, 0.68, 0.55)

func bind_menu_beat(clock: Callable) -> void:
	%Masthead.clock = clock

func drop_shortcuts(path: String) -> bool:
	if not editing_keys:
		return false
	if not _editor.has_method("read_profile"):
		return true
	if path.get_extension().to_lower() == "cfg" or path.get_file().to_lower() == "client.realm":
		_editor.read_profile(path)
	return true

func _edit_judgement() -> void:
	var scene := load("res://pages/play/judgement/judgement.tscn") as PackedScene
	_editor = scene.instantiate()
	_editor.hide()
	$Drawer.process_mode = PROCESS_MODE_DISABLED
	$Drawer.hide()
	add_child(_editor)
	_editor.closed.connect(func(_caption: String) -> void:
		_editor.queue_free()
		_editor = null
		$Drawer.show()
		$Drawer.process_mode = PROCESS_MODE_INHERIT
		%EditJudgement.grab_focus()
	)
	_editor.open({}, %Motion.button_pressed)

func _edit_keys(reset := false) -> void:
	_editor = preload("res://pages/settings/shortcuts.tscn").instantiate()
	_editor.profile = shortcuts
	$Drawer.process_mode = PROCESS_MODE_DISABLED
	$Drawer.hide()
	add_child(_editor)
	if reset:
		_editor.reset_keys()
	_editor.closed.connect(func() -> void:
		_editor = null
		$Drawer.show()
		$Drawer.process_mode = PROCESS_MODE_INHERIT
		list.changed(%KeyRow, shortcuts.values != Profile.DEFAULTS)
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
	if Language.choose(Language.OPTIONS.keys()[index]) != OK:
		language.select(Language.OPTIONS.keys().find(Language.preference()))
		push_warning(tr("settings.save_error"))
	list.changed(%LanguageRow, language.selected != 0)

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready():
		_translate()

func _translate() -> void:
	if not search.text.is_empty():
		list.refresh()

func _safe_area() -> void:
	var safe := DisplayServer.get_display_safe_area()
	var screen := DisplayServer.screen_get_size()
	var margin := Vector2(safe.position.max(screen - safe.end)) * size / Vector2(screen)
	$Drawer.inset = margin.x
	$Drawer.offset_top = margin.y
	$Drawer.offset_bottom = -margin.y

func open(gain: float, muted: bool, motion: bool, mascot: bool, fullscreen: bool,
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
	%Motion.sync(motion)
	%Mascot.sync(mascot)
	set_fullscreen(fullscreen)
	set_level(gain, muted)
	_available(%Output, output_requested.has_connections())
	_available(%Skins, skins_requested.has_connections())
	%Music.visible = playback_requested.has_connections()
	%Masthead.configure(%Music.visible, motion)
	_closing = false
	show()
	list.clear(true)
	if not OS.has_feature("mobile"):
		search.grab_focus()
	$Drawer.reveal(motion)

func set_output_summary(backend: String, hz: int) -> void:
	%Output.text = "%s   ·   %d Hz" % [backend, hz]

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

func set_fullscreen(fullscreen: bool) -> void:
	%Fullscreen.sync(fullscreen)
	list.changed(%Fullscreen, fullscreen)

func set_progress(progress: float) -> void:
	if visible:
		%Wave.progress = progress

func set_track(track: Dictionary, active: bool, peaks: PackedByteArray, progress: float) -> void:
	%Masthead.playing(active)
	%Wave.peaks = peaks
	set_progress(progress)
	%Music.show_track(track, active, %Motion.button_pressed and not $Drawer.animation.is_playing())

func _volume(percent: float) -> void:
	set_level(percent / 100.0, false)
	level_changed.emit(percent / 100.0)

func close() -> void:
	if not visible or _closing:
		return
	_closing = true
	_preview_size(false)
	$Drawer.dismiss(%Motion.button_pressed)

func _shade(amount: float) -> void:
	# Fade the scene behind the drawer. The moving panels must stay opaque.
	self_modulate.a = amount
	backdrop_changed.emit(amount)

func _finish() -> void:
	hide()
	if get_tree().current_scene == self:
		get_tree().quit()
		return
	if is_instance_valid(_origin) and _origin.is_visible_in_tree():
		_origin.grab_focus()

func _gui_input(event: InputEvent) -> void:
	if not editing_keys and event is InputEventMouseButton and event.pressed and event.button_index == MOUSE_BUTTON_LEFT:
		if not $Drawer.get_rect().has_point(event.position):
			close()
			accept_event()

func _input(event: InputEvent) -> void:
	if editing_keys or not is_visible_in_tree() or not event is InputEventKey or not event.pressed:
		return
	if _closing:
		get_viewport().set_input_as_handled()
		return
	var focus := get_viewport().gui_get_focus_owner()
	if (focus == search and search.has_ime_text()) or language.get_popup().visible:
		return
	if focus == %Level or focus == %ScaleLevel:
		if event.keycode == KEY_ESCAPE:
			focus.cancel()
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
