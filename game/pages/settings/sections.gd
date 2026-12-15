extends ScrollContainer
## Keep the whole list in place during navigation. Filtering is reserved for
## text searches and the changed-preferences view.
@onready var banner: Control = %Banner
@onready var sections: VBoxContainer = %Sections
@onready var tabs: VBoxContainer = %Tabs
@onready var search: LineEdit = %Search
@onready var edited: Button = %Edited
@onready var bar := get_v_scroll_bar()
var _jump: Tween
var _cursor: Tween
var _target := 0.0
var _revision := 0
var _resets := {}
var _dragging := false
var _cursor_y := -1.0
@onready var _decoration := [%Banner/Picture, %Banner/Title, %Banner/English, %Banner/Face]

func _ready() -> void:
	for tab: Button in tabs.get_children():
		tab.pressed.connect(navigate.bind(tab.get_index()))
	edited.toggled.connect(_filter_changed)
	search.text_changed.connect(_search)
	bar.value_changed.connect(_scrolled)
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

func register_reset(row: Control, action: Callable, right: int) -> void:
	var button := Button.new()
	button.name = "Restore"
	button.theme_type_variation = &"Skip"
	button.icon = preload("res://pages/settings/restore.tres")
	button.tooltip_text = "settings.restore"
	button.accessibility_name = "settings.restore"
	button.mouse_default_cursor_shape = Control.CURSOR_POINTING_HAND
	button.icon_alignment = HORIZONTAL_ALIGNMENT_CENTER
	button.add_theme_constant_override("icon_max_width", 31)
	button.add_theme_color_override("icon_normal_color", Color("#ffcd79"))
	button.pressed.connect(action)
	button.hide()
	row.add_child(button)
	button.set_anchors_preset(Control.PRESET_CENTER_RIGHT)
	button.offset_left = -right - 54
	button.offset_right = -right
	var center := -23 if row == %Volume or row == %ScaleRow else 0
	button.offset_top = center - 27
	button.offset_bottom = center + 27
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

func _search(_value: String) -> void:
	edited.set_pressed_no_signal(false)
	refresh()

func _filter_changed(enabled: bool) -> void:
	if enabled:
		search.text = ""
	refresh()

func refresh() -> void:
	_revision += 1
	_stop()
	var terms := search.text.strip_edges().to_lower().split(" ", false)
	var found := false
	for section: VBoxContainer in sections.get_children():
		var group := "%s %s %s" % [section.get_meta("keywords"),
			tr(section.get_node("Heading/Title").text), tr(tabs.get_child(section.get_index()).text)]
		var any := false
		for row: Control in section.get_node("Group/Rows").get_children():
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
			row.visible = show_row
			any = any or show_row
		section.visible = any
		found = found or any
	%Empty.text = "settings.unchanged" if edited.button_pressed else "settings.empty"
	%Empty.visible = not found
	scroll_vertical = 0
	_update_selection()

func navigate(index: int) -> void:
	_revision += 1
	if edited.button_pressed or not search.text.is_empty():
		clear()
		var token := _revision
		await get_tree().process_frame
		if token != _revision or not is_visible_in_tree():
			return
	_select(index)
	# Leave a little context above the destination, even when the last two
	# sections are both visible near the end of the list.
	var y: float = 0.0 if index == 0 else sections.position.y + sections.get_child(index).position.y - size.y * 0.25
	_scroll_to(y)

func _scroll_to(y: float) -> void:
	_stop()
	_target = clampf(y, 0, maxf(0, bar.max_value - bar.page))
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
		var step := 116.0 if event.button_index == MOUSE_BUTTON_WHEEL_DOWN else -116.0
		_scroll_to(start + step * event.factor)
		_update_selection(_target)
		get_viewport().set_input_as_handled()
	else:
		_stop()

func _scrolled(value: float) -> void:
	# The search field pins just below the top edge. Move only the artwork
	# and header, keeping the scroll viewport and list layout stable.
	var shift := minf(value, sections.position.y)
	banner.position.y = -shift
	var alpha := 1.0 - smoothstep(0.0, sections.position.y, shift)
	for part in _decoration:
		part.modulate.a = alpha
	if not _jump or not _jump.is_running():
		_update_selection(value)

func _update_selection(y := -1.0) -> void:
	if not is_visible_in_tree():
		return
	if y < 0:
		y = scroll_vertical
	var selected := -1
	var bottom := y > 0 and y >= bar.max_value - bar.page - 1
	for section: Control in sections.get_children():
		if section.visible and (selected == -1 or bottom or sections.position.y + section.position.y <= y + size.y * 0.34):
			selected = section.get_index()
	_select(selected)

func _select(index: int) -> void:
	var indicator: Control = %Indicator
	indicator.visible = index >= 0 and not edited.button_pressed
	if not indicator.visible:
		for tab: Button in tabs.get_children():
			tab.set_pressed_no_signal(false)
		return
	var selected: Button = tabs.get_child(index)
	selected.button_pressed = true
	var y := tabs.position.y + selected.position.y + (selected.size.y - indicator.size.y) * 0.5
	if y == _cursor_y:
		return
	_cursor_y = y
	if _cursor:
		_cursor.kill()
	if %Motion.button_pressed and absf(indicator.position.y - y) > 1:
		_cursor = create_tween().set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)
		_cursor.tween_property(indicator, "position:y", y, 0.27)
	else:
		indicator.position.y = y
