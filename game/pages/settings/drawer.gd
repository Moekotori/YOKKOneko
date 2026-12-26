extends ColorRect

signal shortcuts_changed
signal level_changed(gain: float)
signal level_reset_requested
signal mute_requested
signal fullscreen_requested
signal motion_changed(active: bool)
signal mascot_changed(active: bool)
signal size_requested(factor: float)
signal output_requested
signal offset_opened(panel: Control)
signal skins_requested

const Profile := preload("res://app/shortcuts.gd")
const Visuals := preload("res://app/play_visuals.gd")
var shortcuts := Profile.new()
var visuals := Visuals.new()
var tuning := preload("res://app/play_tuning.gd").new(false)
var _editor: Control
var editing_keys: bool:
	get: return is_instance_valid(_editor)
@onready var search: LineEdit = %Search
@onready var language: OptionButton = %LanguageChoice
@onready var list := %Scroll
var _origin: Control
var _preview: Tween
var _closing := false
var _options_layout: Dictionary = {}
var _sidebar := preload("res://pages/settings/quaver_sidebar.tscn").instantiate()

func _ready() -> void:
	$Drawer.add_child(_sidebar)
	_sidebar.bind(%Tabs, %Edited)
	_sidebar.selected.connect(_pick_section)
	list.section_selected.connect(_sidebar.choose)
	$Drawer.shade_changed.connect(_shade)
	$Drawer.dismissed.connect(_finish)
	$Drawer.close_requested.connect(close)
	shortcuts.restore()
	%KeyRow.sync(shortcuts)
	%KeyRow.edit_requested.connect(func(id: String, index: int):
		_edit_keys()
		_editor.capture_binding(id, index)
	)
	%EditKeys.pressed.connect(_edit_keys)
	if OS.has_feature("mobile"):
		%TestKeys.hide()
		%EditKeys.offset_right = 0
	else:
		%TestKeys.pressed.connect(_test_keys)
	%EditJudgement.pressed.connect(_edit_judgement)
	%EditOffset.pressed.connect(_edit_offset)
	list.register_reset(%OffsetRow, _reset_offset)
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
	list.register_reset(%DimRow, func(): %DimSlider.value = Visuals.DEFAULT_DIM)
	%DimSlider.baseline = Visuals.DEFAULT_DIM
	%DimSlider.value_changed.connect(_visuals_changed)
	%Storyboard.toggled.connect(_visuals_changed)
	list.register_reset(%Mascot, func(): %Mascot.button_pressed = true)
	list.register_reset(%Mute, mute_requested.emit)
	list.register_reset(%Fullscreen, fullscreen_requested.emit)
	%Motion.toggled.connect(func(enabled: bool): list.changed(%Motion, not enabled))
	%Mascot.toggled.connect(func(enabled: bool): list.changed(%Mascot, not enabled))
	%ScaleSlider.value_changed.connect(_scale_changed)
	%ScaleSlider.drag_started.connect(_preview_size.bind(true))
	%ScaleSlider.drag_ended.connect(func(_changed: bool): _preview_size(false))
	%Gain.value_changed.connect(_volume)
	%Mute.pressed.connect(mute_requested.emit)
	%Motion.toggled.connect(motion_changed.emit)
	%Mascot.toggled.connect(mascot_changed.emit)
	%Fullscreen.pressed.connect(fullscreen_requested.emit)
	%Output.pressed.connect(output_requested.emit)
	%Skins.pressed.connect(skins_requested.emit)
	%Motion.toggled.connect(func(enabled: bool):
		if not enabled and not _closing:
			$Drawer.finish_reveal()
	)
	resized.connect(_safe_area)
	_safe_area()
	if visible:
		open(0.55, false, true, true, false, 0.68, 0.68, 0.55)

func drop_shortcuts(path: String) -> bool:
	if not editing_keys:
		return false
	if not _editor.has_method("read_profile"):
		return true
	if path.get_extension().to_lower() == "cfg" or path.get_file().to_lower() == "client.realm":
		_editor.read_profile(path)
	return true

func _test_keys() -> void:
	var scene := load("res://pages/settings/key_test/key_test.tscn") as PackedScene
	_editor = scene.instantiate()
	_editor.profile = shortcuts
	$Drawer.process_mode = PROCESS_MODE_DISABLED
	$Drawer.hide()
	add_child(_editor)
	_editor.closed.connect(func() -> void:
		_editor.queue_free()
		_editor = null
		$Drawer.show()
		$Drawer.process_mode = PROCESS_MODE_INHERIT
		%TestKeys.grab_focus()
	)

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
	_open_play_editor("res://pages/play/offset/offset.tscn")
	offset_opened.emit(_editor)
	_editor.dismissed.connect(func() -> void:
		_show_offsets()
		_close_play_editor(%EditOffset)
	)
	_editor.open(tuning, {}, %Motion.button_pressed)

func _edit_judgement() -> void:
	_open_play_editor("res://pages/play/judgement/judgement.tscn")
	_editor.closed.connect(_close_play_editor.bind(%EditJudgement).unbind(1))
	_editor.open({}, %Motion.button_pressed)

func _open_play_editor(path: String) -> void:
	var scene := load(path) as PackedScene
	_editor = scene.instantiate()
	_editor.hide()
	$Drawer.process_mode = PROCESS_MODE_DISABLED
	$Drawer.hide()
	add_child(_editor)

func _close_play_editor(button: Button) -> void:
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

func _pick_section(index: int) -> void:
	if index == %Tabs.get_child_count():
		%Edited.button_pressed = not %Edited.button_pressed
	else:
		list.navigate(index)

func apply_menu_skin(art: Dictionary) -> void:
	_options_layout = art.get("options_layout", {})
	if not _options_layout.is_empty():
		_sidebar.apply(art)
	_safe_area()

func _safe_area() -> void:
	var margin := Vector2.ZERO
	if OS.has_feature("mobile"):
		var safe := DisplayServer.get_display_safe_area()
		var screen := DisplayServer.screen_get_size()
		margin = Vector2(safe.position.max(screen - safe.end)) * size / Vector2(screen)
	var cfg := _options_layout
	var room := size - 2.0 * margin
	var wide := not cfg.is_empty() and room.x >= 1060 and room.y >= 540
	_sidebar.visible = wide
	$Drawer/Header/Categories.visible = not wide
	%Header.offset_bottom = 100 if wide else 174
	%Scroll.offset_top = 100 if wide else 156
	if wide:
		var padding := minf(cfg["Layout.WindowPadding"], minf((room.x - 1060) * 0.5, (room.y - 500) * 0.5))
		var width := minf(cfg["Layout.Width"], room.x - 2 * padding)
		var height := minf(cfg["Layout.Height"], room.y - 2 * padding)
		var gap := minf(cfg["Layout.Gap"], 32)
		var side := minf(cfg["Layout.SidebarWidth"], width - 766 - gap)
		$Drawer.offset_right = $Drawer.offset_left + width
		$Drawer.inset = (size.x - width) * 0.5
		$Drawer.offset_top = (size.y - height) * 0.5
		$Drawer.offset_bottom = -$Drawer.offset_top
		_sidebar.position = Vector2.ZERO
		_sidebar.size = Vector2(side, height)
		%Header.offset_left = side + gap
		%Scroll.offset_left = side + gap + minf(cfg["Layout.ContentPadding"], 24)
		%Empty.offset_left = side + gap + 50
		return
	%Header.offset_left = 0
	%Scroll.offset_left = 18
	%Empty.offset_left = 50
	$Drawer.offset_right = $Drawer.offset_left + 768
	$Drawer.inset = margin.x
	$Drawer.offset_top = maxf(12.0, margin.y)
	$Drawer.offset_bottom = -$Drawer.offset_top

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
	%Storyboard.sync(visuals.storyboard)
	_show_offsets()
	%DimSlider.set_value_no_signal(visuals.dim)
	_show_visuals()
	%Mascot.sync(mascot)
	set_fullscreen(fullscreen)
	set_level(gain, muted)
	_available(%Output, output_requested.has_connections())
	_available(%Skins, skins_requested.has_connections())
	_closing = false
	show()
	list.reset_for_open()
	if not OS.has_feature("mobile"):
		search.grab_focus()
	$Drawer.reveal(motion)

func _visuals_changed(_value: Variant) -> void:
	visuals.set_gameplay(%Storyboard.button_pressed, roundi(%DimSlider.value))
	_show_visuals()

func _show_visuals() -> void:
	%DimLevel.sync()
	list.changed(%DimRow, visuals.dim != Visuals.DEFAULT_DIM)
	list.changed(%Storyboard, not visuals.storyboard)

func _exit_tree() -> void:
	visuals.save()

func set_output_summary(backend: String, hz: int) -> void:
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

func set_fullscreen(fullscreen: bool) -> void:
	%Fullscreen.sync(fullscreen)
	list.changed(%Fullscreen, fullscreen)

func _volume(percent: float) -> void:
	set_level(percent / 100.0, false)
	level_changed.emit(percent / 100.0)

func close() -> void:
	if not visible or _closing:
		return
	%DimLevel.release_focus()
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
	if editing_keys or not is_visible_in_tree() or not event is InputEventKey or not event.pressed:
		return
	if _closing:
		get_viewport().set_input_as_handled()
		return
	var focus := get_viewport().gui_get_focus_owner()
	if (focus == search and search.has_ime_text()) or language.get_popup().visible:
		return
	if focus == %Level or focus == %ScaleLevel or focus == %DimLevel:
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
