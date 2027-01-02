extends ColorRect
signal closed

const Tuning := preload("res://app/play_tuning.gd")
const PageTurn := preload("res://components/transitions/page_turn.gd")
const Profiles := preload("res://app/hud_profiles.gd")
const Shortcuts := preload("res://app/shortcuts.gd")
const Draft := preload("res://pages/play/hud/draft.gd")
const Visuals := preload("res://app/play_visuals.gd")
const DIRECTIONS := {KEY_LEFT: Vector2.LEFT, KEY_RIGHT: Vector2.RIGHT, KEY_UP: Vector2.UP, KEY_DOWN: Vector2.DOWN}

var _tuning: Tuning
var _shortcuts: Shortcuts
var _mania := false
var _draft: Draft
var _other_keys := 9
var _title := "Blue Signal"
var _version := ""
var _fullscreen := false
var _preview_hint: Tween
var _motion := false
@onready var _modes := {4: %Four, 7: %Seven, 0: %Other}
@onready var _field_in := preload("res://components/motion/reveal.gd").new(%Field)
@onready var _entrance := preload("res://components/panel_entrance.gd").new(self, $Body)

func _ready() -> void:
	set_process_input(false)
	%Cancel.pressed.connect(_cancel)
	%Apply.pressed.connect(_apply)
	%Reset.pressed.connect(_replace.bind(-1))
	%Undo.pressed.connect(_step.bind(false))
	%Redo.pressed.connect(_step.bind(true))
	%DanToggle.pressed.connect(_toggle.bind("DanMeter"))
	%Animate.toggled.connect(_animate)
	%Snap.toggled.connect(func(on: bool) -> void: %Handles.snapping = on)
	%Preview.pressed.connect(_preview.bind(true))
	%ExitPreview.pressed.connect(_preview.bind(false))
	%Preset.item_selected.connect(_preset)
	%Share.transferred.connect(_transferred)
	%SkinChooser.loading.connect(_loading)
	%SkinChooser.updated.connect(_presented)
	%SkinChooser.copy_requested.connect(_open_copy)
	%CopyLayout.preview_changed.connect(_refresh)
	%CopyLayout.finished.connect(_end_copy)
	for mode: int in _modes:
		_modes[mode].pressed.connect(_switch.bind(mode))
	%Handles.picked.connect(_pick)
	%Handles.moved.connect(_move)
	%Handles.resized_item.connect(_adjust)
	%Inspector.picked.connect(_pick)
	%Inspector.visibility_requested.connect(_toggle)
	%Inspector.restore_requested.connect(_restore)
	%Inspector.duplicate_requested.connect(_duplicate)
	%Inspector.remove_requested.connect(_remove)
	%Inspector.image_requested.connect(_import_picture)
	%Inspector.adjusted.connect(_adjust)
	%Inspector.coordinate.connect(_coordinate)
	for component in [%Handles, %Inspector]:
		component.began.connect(func() -> void: _draft.begin())
		component.ended.connect(_finish)
	resized.connect(_safe_area)
	$Body/Area.resized.connect(_fit)
	if visible:
		open(Tuning.new(false), Shortcuts.new(), Visuals.new(), false)

func open(tuning: Tuning, shortcuts: Shortcuts, visuals: Visuals, motion: bool,
		chart := {}, cover: Texture2D = null, library: Node = null, round_source: Node = null,
		requested_skin: Variant = null) -> void:
	%SkinChooser.bind(library, %Field, round_source)
	_tuning = tuning
	_shortcuts = shortcuts
	_mania = Shortcuts.mania_layout(chart.get("format", ""))
	var keys := int(chart.get("keys", 4))
	if keys in Shortcuts.WIDTHS and keys not in [4, 7]:
		_other_keys = keys
	var defaults := {}
	for id: String in Profiles.ITEMS:
		defaults[id] = %Field.HudDefaultVisible(id)
	_draft = Draft.new(tuning.hud, keys, defaults)
	%Share.bind(_draft, tuning.hud)
	_title = chart.get("title", "Blue Signal")
	_version = chart.get("version", "")
	%Field.SetHudMetadata(chart)
	if cover:
		%Stage.get_node("Backdrop").texture = cover
	%Stage.get_node("Shade").color.a = visuals.dim / 100.0
	_motion = motion
	%SkinChooser.motion = motion
	%Snap.motion_enabled = motion
	%DanToggle.motion_enabled = motion
	%Inspector.set_motion(motion)
	%Animate.set_pressed_no_signal(not motion)
	_animate(not motion)
	show()
	set_process_input(true)
	_safe_area()
	_switch(_draft.mode, requested_skin)
	_entrance.play(motion)

func _safe_area() -> void:
	if not is_node_ready():
		return
	if OS.has_feature("mobile"):
		var screen := DisplayServer.screen_get_size()
		var safe := DisplayServer.get_display_safe_area().intersection(Rect2i(Vector2i.ZERO, screen))
		if safe.has_area():
			var factor := size / Vector2(screen)
			$Body.position = Vector2(safe.position) * factor
			$Body.size = Vector2(safe.size) * factor
	_fit()

func _fit() -> void:
	if not _draft or not is_visible_in_tree():
		return
	var area: Rect2 = Rect2(Vector2.ZERO, $Body.size) if _fullscreen else $Body/Area.get_rect()
	var logical: Vector2 = $Body.size
	var factor := minf(area.size.x / logical.x, area.size.y / logical.y)
	%Stage.size = logical
	%Stage.scale = Vector2.ONE * factor
	%Stage.position = area.get_center() - logical * factor * 0.5
	$Body/Area.fit(Rect2(%Stage.position - $Body/Area.position, logical * factor))
	_refresh()

func _preview(full: bool) -> void:
	PageTurn.section(self, _motion, full)
	_fullscreen = full
	for node in [$Body/Area, $Body/Header, $Body/Tools, $Body/Foot, %Inspector, %Handles, %SkinChooser, %Preset]:
		node.visible = not full
	%ExitPreview.visible = full
	if _preview_hint:
		_preview_hint.kill()
	if full:
		var hint: Control = %ExitPreview.get_node("Hint")
		hint.modulate.a = 1.0
		_preview_hint = create_tween()
		_preview_hint.tween_interval(1.45)
		_preview_hint.tween_property(hint, "modulate:a", 0.0, 0.16 if _motion else 0.0)
	_fit()

func _animate(paused: bool) -> void:
	%Field.set_process(not paused)
	%Animate.get_node("Icon").glyph = "play" if paused else "pause"
	%Animate.tooltip_text = "hud.animate" if paused else "hud.freeze"
	%Animate.accessibility_name = %Animate.tooltip_text

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready() and _draft:
		_presets(_draft.mode)
		_refresh()

func _loading() -> void:
	%DanToggle.disabled = true
	%Share.disabled = true
	%Handles.release()
	_finish()
	$Body/Loading.show()
	%Apply.disabled = true
	%Inspector.process_mode = Node.PROCESS_MODE_DISABLED

func _presented(id: String) -> void:
	%DanToggle.disabled = false
	%Share.disabled = false
	_draft.select_skin(id)
	$Body/Loading.hide()
	if _motion:
		_field_in.play(0.42)
	%Apply.disabled = false
	%Inspector.process_mode = Node.PROCESS_MODE_INHERIT
	_presets(_draft.mode)
	_refresh()

func _switch(mode: int, requested: Variant = null) -> void:
	_finish()
	if _motion and _draft.mode != mode and not %SkinChooser.busy:
		_field_in.play(0.42)
	_draft.mode = mode
	for id: int in _modes:
		_modes[id].set_pressed_no_signal(id == mode)
	$Body/Header/Modes.select(_modes[mode], _motion)
	var keys := mode if mode else _other_keys
	%Field.Setup(_shortcuts.lanes(keys, _mania), _tuning.value("width"), _tuning.value("line"))
	%SkinChooser.switch_mode(keys, requested)
	_presets(mode)
	_refresh()

func _presets(mode: int) -> void:
	%Preset.clear()
	%Preset.add_item("hud.preset")
	%Preset.set_item_disabled(0, true)
	%Preset.add_item("hud.minimal")
	%Preset.add_item("hud.detailed")
	%Preset.add_separator()
	for other: int in _modes:
		if other != mode:
			%Preset.add_item(tr("hud.copy") % tr(_modes[other].text))
			%Preset.set_item_metadata(%Preset.item_count - 1, other)
	%Preset.add_separator()
	%Preset.add_item("hud.live_preset")
	%Preset.set_item_metadata(%Preset.item_count - 1, -4)
	%Preset.add_item("hud.training_preset")
	%Preset.set_item_metadata(%Preset.item_count - 1, -5)
	if %SkinChooser.catalog:
		%Preset.add_separator()
		%Preset.add_item("hud.copy_skin")
		%Preset.set_item_metadata(%Preset.item_count - 1, "skin")
	%Preset.select(0)

func _preset(index: int) -> void:
	%Preset.select(0)
	var source: Variant = %Preset.get_item_metadata(index)
	if source is String:
		_open_copy()
	else:
		_replace(-1 - index if index in [1, 2] else int(source))

func _copy_controls(copying: bool) -> void:
	PageTurn.section(self, _motion, copying)
	for node in [$Body/Area, $Body/Header/Divider, $Body/Header/Modes, %DanToggle, %Share, $Body/Tools, $Body/Foot, %Inspector, %Handles, %SkinChooser, %Preset]:
		node.visible = not copying
	$Body/Header/Title.text = "hud.copy_layout" if copying else "hud.title"
	%Apply.text = "hud.copy_confirm" if copying else "hud.apply"
	%Apply.disabled = false

func _open_copy() -> void:
	if %SkinChooser.busy:
		return
	_finish()
	%SkinChooser.dismiss()
	_copy_controls(true)
	%CopyLayout.open(_draft, %SkinChooser.catalog, %SkinChooser.browser.active.title)

func _end_copy(confirm: bool) -> void:
	if confirm:
		%CopyLayout.copy()
	%CopyLayout.dismiss()
	_copy_controls(false)
	_refresh()
	if confirm and not _draft.clearing:
		%Hint.text = "hud.copied"

func _cancel() -> void:
	if %CopyLayout.visible:
		_end_copy(false)
	else:
		close()

func _replace(source: int) -> void:
	var preset := {}
	if source in [-4, -5]:
		var live := preload("res://pages/play/hud/live_preset.gd").new(%Stage.size, %Field.HudBounds(Profiles.AREA))
		preset = live.training(%Field) if source == -5 else live.build(%Field)
		source = -4
	_draft.replace(source, preset)
	_refresh()

func reset_all() -> void:
	_draft.restore_all()
	_refresh()

func _pick(id: String) -> void:
	_finish()
	_draft.selected = id
	_refresh()

func _initial(id: String) -> Dictionary:
	if (id not in Profiles.EXTRAS and id not in Profiles.TRAINING) or _draft.current.has(id):
		return {}
	return %Handles.placement(%Field.HudInsetBounds()).initial(id, %Field.HudBounds(id))

func _toggle(id: String) -> void:
	_draft.toggle(id, _initial(id))
	_refresh()

func _restore() -> void:
	_draft.restore_item()
	_refresh()

func _duplicate() -> void:
	if not _draft.can_duplicate():
		return
	var source: Rect2 = %Field.HudBounds(_draft.selected)
	_draft.duplicate_item(%Handles.placement(%Field.HudInsetBounds()).copy_center(source))
	_refresh()

func _remove(id: String) -> void:
	_finish()
	_draft.selected = id
	_draft.remove_item()
	_refresh()

func _transferred(status: String, success: bool) -> void:
	_refresh()
	%Hint.text = status
	%Hint.modulate = Color.WHITE if success else Color("ffc582")

func _import_picture(path: String) -> void:
	if Profiles.kind(_draft.selected) != "Image":
		return
	var id := _tuning.hud.pictures.import_file(path)
	if not id:
		%Hint.text = "hud.image_error"
		%Hint.modulate = Color("ffc582")
		return
	_draft.begin()
	_adjust("image", id)
	_finish()

func _adjust(property: String, value: Variant) -> void:
	if property in ["template", "image", "style"] and not _draft.shown(_draft.selected):
		var initial := _initial(_draft.selected)
		for key: String in initial:
			_draft.change(key, initial[key])
		_draft.change("visible", true)
	_draft.change(property, value)
	_refresh()

func _move(at: Vector2) -> void:
	var box: Rect2 = %Field.HudBounds(_draft.selected)
	var area: Vector2 = %Stage.size
	var half := box.size / 2.0
	var center := at.clamp(half, area - half)
	_draft.change("center", center / area)
	_refresh()

func _coordinate(axis: int, value: float) -> void:
	var box: Rect2 = %Field.HudBounds(_draft.selected)
	var point := box.get_center()
	point[axis] = value
	_draft.begin()
	_move(point)
	_finish()

func _finish() -> void:
	_draft.finish()
	_history()

func _step(redo: bool) -> void:
	_draft.step(redo)
	_switch(_draft.mode, _draft.skin)

func _history() -> void:
	%Undo.disabled = not _draft.can_undo
	%Redo.disabled = not _draft.can_redo
	for button in [%Undo, %Redo]:
		button.get_node("Icon").modulate.a = 0.28 if button.disabled else 0.88

func _refresh() -> void:
	if %SkinChooser.busy:
		return
	var version := _version if _version else "%dK  /  Pulse" % (_draft.mode if _draft.mode else _other_keys)
	if %CopyLayout.visible:
		%Apply.disabled = not %CopyLayout.can_copy
		%Field.SetHudLayout(_tuning.hud.display(%CopyLayout.preview), _title, version)
		return
	_draft.ensure_selection()
	%DanToggle.sync(_draft.shown("DanMeter"))
	%Hint.modulate = Color.WHITE
	%Hint.text = %Inspector.hint(_draft.selected)
	if _draft.selected == Profiles.AREA:
		%Hint.text = "hud.full_height" if _draft.value("scale") * _draft.value("height") >= 10000 else "hud.area_hint"
	var display := _tuning.hud.display(_draft.current)
	var entry: Dictionary = display.get(_draft.selected, {})
	if _draft.clearing:
		%Hint.text = "hud.reset_all_hint"
	elif entry.has("image") and _draft.shown(_draft.selected) and not entry.has("texture"):
		%Hint.text = "hud.image_missing"
		%Hint.modulate = Color("f3d398")
	%Field.SetHudLayout(display, _title, version)
	var boxes := {Profiles.AREA: %Field.HudBounds(Profiles.AREA)}
	for id: String in _draft.ids():
		if _draft.shown(id):
			boxes[id] = %Field.HudBounds(id)
	%Handles.display(_draft.selected, boxes, _draft.current.get(_draft.selected, {}))
	%Inspector.sync(_draft, %Field.HudBounds(_draft.selected), %Stage.size, %Field.HudUsesArtwork(_draft.selected), boxes[Profiles.AREA].size)
	%Reset.disabled = _draft.current.is_empty()
	_history()

func _apply() -> void:
	if %SkinChooser.busy:
		return
	if %CopyLayout.visible:
		if %CopyLayout.can_copy:
			_end_copy(true)
		return
	if _draft.commit() != OK:
		%Hint.text = "studio.save_error"
		%Hint.modulate = Color("ffc582")
		return
	close()

func close() -> void:
	_tuning.hud.release_pictures()
	set_process_input(false)
	hide()
	%Field.set_process(false)
	closed.emit()
	if self == get_tree().current_scene:
		get_tree().quit()

func _input(event: InputEvent) -> void:
	if not is_visible_in_tree() or %Share.picking() or %Preset.get_popup().visible or %Inspector.picking_color() or not event.is_pressed():
		return
	var back: bool = event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_XBUTTON1
	if not back and not event is InputEventKey:
		return
	var code: Key = KEY_ESCAPE if back else event.keycode
	if %CopyLayout.visible:
		if %CopyLayout.handle(event, code):
			get_viewport().set_input_as_handled()
		return
	if %SkinChooser.busy:
		if code == KEY_ESCAPE:
			_cancel()
			get_viewport().set_input_as_handled()
		return
	if %SkinChooser.is_open():
		if code == KEY_ESCAPE:
			%SkinChooser.dismiss()
			get_viewport().set_input_as_handled()
		return
	if code == KEY_ESCAPE and %Inspector.dismiss_tokens():
		get_viewport().set_input_as_handled()
		return
	var focus := get_viewport().gui_get_focus_owner()
	if focus is LineEdit and is_ancestor_of(focus):
		if code != KEY_ESCAPE:
			return
		focus.release_focus()
	elif event.is_echo() and not DIRECTIONS.has(code):
		pass
	elif code == KEY_ESCAPE:
		if _fullscreen:
			_preview(false)
		else:
			close()
	elif code == KEY_SPACE:
		_preview(not _fullscreen)
	elif _fullscreen:
		return
	elif event.is_command_or_control_pressed() and code == KEY_D:
		_duplicate()
	elif event.is_command_or_control_pressed() and code in [KEY_Z, KEY_Y]:
		_step(code == KEY_Y or event.shift_pressed)
	elif code in [KEY_ENTER, KEY_KP_ENTER]:
		_apply()
	elif code in [KEY_EQUAL, KEY_PLUS, KEY_KP_ADD, KEY_MINUS, KEY_KP_SUBTRACT]:
		var direction := -1 if code in [KEY_MINUS, KEY_KP_SUBTRACT] else 1
		_draft.begin()
		_adjust("scale", _draft.value("scale") + direction * (1 if event.shift_pressed else 5))
		_finish()
	elif code == KEY_DELETE:
		if _draft.selected.contains("_"):
			_remove(_draft.selected)
		else:
			_toggle(_draft.selected)
	elif DIRECTIONS.has(code):
		var rect: Rect2 = %Field.HudBounds(_draft.selected)
		_draft.begin()
		_move(rect.get_center() + DIRECTIONS[code] * (10 if event.shift_pressed else 1))
		_finish()
	else:
		return
	get_viewport().set_input_as_handled()
