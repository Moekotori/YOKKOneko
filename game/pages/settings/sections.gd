extends ScrollContainer
## Keep the whole list in place during navigation. Filtering is reserved for
## text searches and the changed-preferences view.
@onready var header: Control = %Header
@onready var sections: VBoxContainer = %Sections
@onready var tabs: VBoxContainer = %Tabs
@onready var search: LineEdit = %Search
@onready var _search_icon: TextureRect = %Search/Icon
@onready var _search_shortcut: Label = %Search/Shortcut
@onready var edited: Button = %Edited
@onready var bar := get_v_scroll_bar()
@onready var _title: Label = %Header/Title
@onready var _masthead: Control = %Masthead
@onready var _indicator: Control = %Indicator
var _jump: Tween
var _cursor: Tween
var _cursor_y := -1.0
var _target := 0.0
var _revision := 0
var _resets := {}
var _dragging := false
var _current := -1
var _hovered := -1
var _fade: Tween
var _results: Tween
var _unfold: Tween

func _ready() -> void:
	for tab: Button in tabs.get_children():
		tab.pressed.connect(navigate.bind(tab.get_index()))
		if not OS.has_feature("mobile"):
			tab.tooltip_text = "Ctrl+%d" % (tab.get_index() + 1)
	for section: Control in sections.get_children():
		section.mouse_entered.connect(_hover.bind(section.get_index()))
		section.mouse_exited.connect(_hover.bind(-1))
	edited.toggled.connect(_filter_changed)
	%Empty/All.pressed.connect(_show_all)
	search.text_changed.connect(_search)
	search.focus_entered.connect(_search_hint)
	search.focus_exited.connect(_search_hint)
	bar.value_changed.connect(_scrolled)
	%Motion.toggled.connect(_motion_changed)
	for slider: HSlider in [%Gain, %ScaleSlider]:
		slider.drag_started.connect(func(): _dragging = true)
		slider.drag_ended.connect(_end_drag)
	scroll_started.connect(_stop)
	sections.sort_children.connect(_update_selection, CONNECT_DEFERRED)
	%Fullscreen.visible = not OS.has_feature("mobile")

func _end_drag(_changed: bool) -> void:
	_dragging = false
	if edited.button_pressed:
		refresh()

func _motion_changed(enabled: bool) -> void:
	if enabled:
		return
	if _jump and _jump.is_running():
		_stop()
		scroll_vertical = roundi(_target)
	if _cursor:
		_cursor.kill()
		_indicator.position.y = _cursor_y
		_indicator.scale.x = 1.0
	if _results:
		_results.kill()
		sections.modulate.a = 1.0
		%Empty.modulate.a = 1.0
	if _unfold and _unfold.is_running():
		_unfold.kill()
		_pin(scroll_vertical)
	_emphasize()

func register_reset(row: Control, action: Callable) -> void:
	var button := Button.new()
	button.name = "Restore"
	button.theme_type_variation = &"Restore"
	button.icon = preload("res://pages/settings/restore.tres")
	button.tooltip_text = "settings.restore"
	button.accessibility_name = "settings.restore"
	button.mouse_default_cursor_shape = Control.CURSOR_POINTING_HAND
	# Consume the click here so restoring a checkbox cannot toggle it again.
	button.mouse_filter = Control.MOUSE_FILTER_STOP
	button.icon_alignment = HORIZONTAL_ALIGNMENT_CENTER
	button.pressed.connect(action)
	button.hide()
	row.add_child(button)
	# Put restores in the shared left margin, next to the corresponding label.
	button.position = Vector2(-36, 2 if row is CheckButton else -6)
	button.size = Vector2(36, 44)
	_resets[row] = button

func changed(row: Control, modified: bool) -> void:
	var button: Button = _resets[row]
	if button.visible == modified:
		return
	button.visible = modified
	%ChangedMark.visible = _resets.values().any(func(item: Button): return item.visible)
	if edited.button_pressed and not _dragging:
		refresh.call_deferred()

func clear() -> void:
	edited.set_pressed_no_signal(false)
	search.text = ""
	refresh()

func _show_all() -> void:
	clear()
	if not OS.has_feature("mobile"):
		search.grab_focus()

func _search(_value: String) -> void:
	edited.set_pressed_no_signal(false)
	refresh()

func _filter_changed(enabled: bool) -> void:
	if enabled:
		search.text = ""
	refresh()

func _search_hint() -> void:
	# Focus can leave the field after its decorations have exited the tree.
	if not is_instance_valid(_search_icon) or not is_instance_valid(_search_shortcut):
		return
	_search_icon.visible = search.text.is_empty()
	_search_icon.self_modulate = search.get_theme_color("caret_color") if search.has_focus() else Color.WHITE
	_search_shortcut.visible = not OS.has_feature("mobile") and search.text.is_empty() and not search.has_focus()

func refresh() -> void:
	_revision += 1
	_stop()
	var previous_fold := -header.position.y if scroll_vertical > 0 else 0.0
	_search_hint()
	var terms := search.text.strip_edges().to_lower().split(" ", false)
	var found := false
	var changed_rows := false
	for section: PanelContainer in sections.get_children():
		var group := "%s %s" % [section.get_meta("keywords"), tr(section.get_node("Fields/Title").text)]
		var any := false
		for row: Control in section.get_node("Fields/Rows").get_children():
			var show_row := row != %Fullscreen or not OS.has_feature("mobile")
			if edited.button_pressed:
				show_row = show_row and _resets.has(row) and _resets[row].visible
			elif not terms.is_empty():
				var label: String = row.text if row is Button else row.get_node("Label").text
				var words := ("%s %s %s" % [group, row.get_meta("keywords"), tr(label)]).to_lower()
				for term in terms:
					if term not in words:
						show_row = false
						break
			changed_rows = changed_rows or row.visible != show_row
			row.visible = show_row
			any = any or show_row
		section.visible = any
		found = found or any
	%Empty/Message.text = "settings.unchanged" if edited.button_pressed else "settings.empty"
	%Empty.visible = not found
	if changed_rows:
		_show_results(sections if found else %Empty)
	# Tab from a query goes to the matching setting, before the music controls.
	search.focus_next = NodePath()
	if not found:
		search.focus_next = search.get_path_to(%Empty/All)
	elif not terms.is_empty() and is_visible_in_tree():
		var first := sections.find_next_valid_focus()
		if first and sections.is_ancestor_of(first):
			search.focus_next = search.get_path_to(first)
	scroll_vertical = 0
	if previous_fold > 0 and %Motion.button_pressed and (edited.button_pressed or not terms.is_empty()):
		# A short result list resets the scroll bar in one frame. Ease the pinned
		# search and artwork back without deferring text edits or keyboard focus.
		_pin(previous_fold)
		_unfold = create_tween().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
		_unfold.tween_method(_pin, previous_fold, 0.0, 0.21)
	_current = -1
	_update_selection()

func _show_results(content: Control) -> void:
	if _results:
		_results.kill()
	sections.modulate.a = 1.0
	%Empty.modulate.a = 1.0
	if not %Motion.button_pressed or not is_visible_in_tree():
		return
	# Only animate when a row enters or leaves. Further typing stays steady.
	_results = create_tween().set_ease(Tween.EASE_OUT).set_trans(Tween.TRANS_CUBIC)
	_results.tween_property(content, "modulate:a", 1.0, 0.17).from(0.34)

func navigate(index: int) -> void:
	_revision += 1
	if edited.button_pressed or not search.text.is_empty():
		clear()
		var token := _revision
		await get_tree().process_frame
		if token != _revision or not is_visible_in_tree():
			return
	_select(index)
	_scroll_to(_destination(index))

func _destination(index: int) -> float:
	if index == 0:
		return 0.0
	# Leave space below the last group. Short lists still have a separate
	# stopping point for each tab, even when several groups fit on screen.
	var available := maxf(0, bar.max_value - bar.page)
	var count := sections.get_child_count()
	var top: float = sections.position.y + sections.get_child(index).position.y - size.y * 0.10
	return minf(top, available if index == count - 1 else available * index / count)

func _scroll_to(y: float) -> void:
	_stop()
	_target = clampf(y, 0, maxf(0, bar.max_value - bar.page))
	if scroll_vertical == roundi(_target):
		return
	if not %Motion.button_pressed:
		scroll_vertical = roundi(_target)
		return
	_jump = create_tween().set_trans(Tween.TRANS_QUART).set_ease(Tween.EASE_OUT)
	_jump.tween_property(self, "scroll_vertical", roundi(_target), 0.29)

func _stop() -> void:
	if _jump:
		_jump.kill()
		_jump = null

func _input(event: InputEvent) -> void:
	if not is_visible_in_tree() or not event is InputEventMouseButton or not event.pressed:
		return
	if not get_global_rect().has_point(event.position):
		return
	if event.button_index in [MOUSE_BUTTON_WHEEL_DOWN, MOUSE_BUTTON_WHEEL_UP]:
		var start := _target if _jump and _jump.is_running() else float(scroll_vertical)
		var distance := bar.max_value - bar.page
		if distance <= 0:
			return
		var step := minf(116.0, distance / sections.get_child_count())
		var direction := 1 if event.button_index == MOUSE_BUTTON_WHEEL_DOWN else -1
		_scroll_to(start + direction * step * event.factor)
		_update_selection(_target)
		get_viewport().set_input_as_handled()
	else:
		_stop()

func _scrolled(value: float) -> void:
	if _unfold:
		_unfold.kill()
		_unfold = null
	_pin(value)
	if not _jump or not _jump.is_running():
		_update_selection(value)

func _pin(value: float) -> void:
	var shift := minf(value, sections.position.y)
	header.position.y = -shift
	_title.modulate.a = 1.0 - smoothstep(0.0, sections.position.y * 0.60, shift)
	_masthead.modulate.a = _title.modulate.a
	_masthead.visible = _title.modulate.a > 0.0

func _update_selection(y := -1.0) -> void:
	if not is_visible_in_tree():
		return
	if y < 0:
		y = scroll_vertical
	var selected := -1
	for section: Control in sections.get_children():
		if not section.visible:
			continue
		if selected == -1 or y > (_destination(selected) + _destination(section.get_index())) * 0.5:
			selected = section.get_index()
	if selected != _current or selected < 0:
		_select(selected)

func _hover(index: int) -> void:
	if index == _hovered:
		return
	_hovered = index
	_emphasize()

func _emphasize() -> void:
	var filtering := edited.button_pressed or not search.text.is_empty()
	if _fade:
		_fade.kill()
	var animate: bool = %Motion.button_pressed and is_visible_in_tree() and not %Empty.visible
	if animate:
		_fade = create_tween().set_parallel().set_trans(Tween.TRANS_QUART).set_ease(Tween.EASE_OUT)
	for section: Control in sections.get_children():
		var bright := filtering or section.get_index() == _current or section.get_index() == _hovered
		var tint := Color.WHITE if bright else Color(0.76, 0.77, 0.82)
		if animate and section.visible:
			_fade.tween_property(section, "modulate", tint, 0.2)
		else:
			section.modulate = tint

func _select(index: int) -> void:
	_current = index
	_emphasize()
	_indicator.visible = edited.button_pressed or index >= 0
	var selected: Button
	if edited.button_pressed or index < 0:
		for tab: Button in tabs.get_children():
			tab.set_pressed_no_signal(false)
		if not edited.button_pressed:
			return
		selected = edited
	else:
		selected = tabs.get_child(index)
		selected.button_pressed = true
	var y := selected.position.y + (selected.size.y - _indicator.size.y) * 0.5
	if selected != edited:
		y += tabs.position.y
	if is_equal_approx(_cursor_y, y):
		return
	_cursor_y = y
	if _cursor:
		_cursor.kill()
	if %Motion.button_pressed and absf(_indicator.position.y - y) > 1:
		_cursor = create_tween().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
		_cursor.tween_property(_indicator, "position:y", y, 0.21)
		_cursor.parallel().tween_property(_indicator, "scale:x", 0.93, 0.07)
		_cursor.parallel().tween_property(_indicator, "scale:x", 1.025, 0.10).from(0.93).set_delay(0.07)
		_cursor.parallel().tween_property(_indicator, "scale:x", 1.0, 0.10).from(1.025).set_delay(0.17)
	else:
		_indicator.position.y = y
		_indicator.scale.x = 1.0
