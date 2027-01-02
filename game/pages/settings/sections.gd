extends ScrollContainer
signal section_selected(index: int)
## Keep the whole list in place during navigation. Filtering is reserved for
## text searches and the changed-preferences view.
@onready var header: Control = %Header
@onready var sections: VBoxContainer = %Sections
@onready var tabs: HBoxContainer = %Tabs
@onready var search: LineEdit = %Search
@onready var edited: Button = %Edited
@onready var _count: Label = %ChangedMark
@onready var bar := get_v_scroll_bar()
@onready var _shadow: TextureRect = %Header/Shadow
@onready var _indicator: Panel = %Indicator
@onready var _rows := %RowCursor
@onready var _motion: CheckButton = %Motion
var _unavailable: Array[Control] = []
var _jump: Tween
var _target := 0.0
var _revision := 0
var _reflow_pending := false
var _resets := {}
var _bump: Tween
var _dragging := false
var _current := -1
var _hovered := -1
var _results: Tween
var _unfold: Tween
var _return_y := -1.0
var _return_tab := -1
var _gaps := PackedFloat32Array()
var _safe_top := 0.0

func set_safe_margins(top: float, bottom: float) -> void:
	# Inset the pinned header and list without moving the drawer background.
	header.position.y += top - _safe_top
	offset_top += top - _safe_top
	offset_bottom = -bottom
	_safe_top = top

func _ready() -> void:
	for tab: Button in tabs.get_children():
		tab.pressed.connect(navigate.bind(tab.get_index()))
		if not OS.has_feature("mobile"):
			tab.tooltip_text = "Ctrl+%d" % (tab.get_index() + 1)
	for section: Control in sections.get_children():
		section.mouse_entered.connect(_hover.bind(section.get_index()))
		section.mouse_exited.connect(_hover.bind(-1))
		for row: Control in section.get_node("Fields/Rows").get_children():
			_rows.register(row, section.get_index())
	_rows.focused.connect(_reveal_row)
	edited.toggled.connect(_filter_changed)
	%Empty/All.pressed.connect(show_all)
	search.text_changed.connect(_search)
	search.text_submitted.connect(func(_text: String): move_focus(1))
	bar.value_changed.connect(_scrolled)
	_motion.toggled.connect(_motion_changed)
	for slider: HSlider in sections.find_children("*", "HSlider", true, false):
		slider.drag_started.connect(func(): _dragging = true)
		slider.drag_ended.connect(_end_drag)
	scroll_started.connect(_stop)
	visibility_changed.connect(_visibility_changed)
	sections.sort_children.connect(_layout_changed, CONNECT_DEFERRED)
	tabs.sort_children.connect(_align_tab, CONNECT_DEFERRED)
	if OS.has_feature("mobile"):
		_unavailable.assign([%WindowModeRow, %ResolutionRow, %FrameRow, %FocusPause])
	if not OS.has_feature("windows"):
		_unavailable.append(%RawInput)
		_unavailable.append(%SyncRow)
		_unavailable.append(%BroadcastRow)
		_unavailable.append(%DiscordRow)
	for row in _unavailable:
		row.hide()

func _align_tab() -> void:
	if _current >= 0 and not edited.button_pressed:
		var tab := tabs.get_child(_current) as Button
		_indicator.move_to(tab.position.x, tab.size.x, false)

func _visibility_changed() -> void:
	if not is_visible_in_tree():
		_dragging = false
		_rows.clear()
		_hover(-1)
		_stop()
		_indicator.settle()
		_finish_results()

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
	_indicator.settle()
	_finish_results()
	if _bump:
		_bump.kill()
		_count.scale = Vector2.ONE
	if _unfold and _unfold.is_running():
		_unfold.kill()
		_pin(scroll_vertical)
	_emphasize()

func register_reset(row: Control, action: Callable) -> void:
	_resets[row] = make_restore(row, action)

func make_restore(row: Control, action: Callable) -> Button:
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
	var line_height := 32.0 if row == %KeyRow else row.custom_minimum_size.y
	button.position = Vector2(-36, (line_height - 44) * 0.5)
	button.size = Vector2(36, 44)
	return button

func changed(row: Control, modified: bool) -> void:
	var button: Button = _resets[row]
	if button.visible == modified:
		return
	button.visible = modified
	var count := 0
	for restore: Button in _resets.values():
		if restore.visible:
			count += 1
	_count.text = str(count)
	_count.visible = count > 0
	if _bump:
		_bump.kill()
	_count.scale = Vector2.ONE
	if _motion.button_pressed and _count.is_visible_in_tree():
		_bump = create_tween().set_trans(Tween.TRANS_QUART).set_ease(Tween.EASE_OUT)
		_bump.tween_property(_count, "scale", Vector2.ONE, 0.25).from(Vector2.ONE * 1.32)
	if edited.button_pressed and not _dragging:
		refresh.call_deferred()

func reset_for_open() -> void:
	%Equalizer.button_pressed = false
	clear(true)
	# A fresh opening starts on Audio, even if the previous session ended on a different tab.
	_indicator.settle()

func clear(reset_position := false) -> void:
	if reset_position:
		_return_y = -1.0
	edited.set_pressed_no_signal(false)
	search.text = ""
	refresh()

func show_all() -> void:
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

func refresh() -> void:
	_revision += 1
	var terms := search.text.strip_edges().to_lower().split(" ", false)
	var filtering := edited.button_pressed or not terms.is_empty()
	%Equalizer.set_filtering(filtering)
	if filtering and _return_y < 0:
		_return_y = _target if _jump and _jump.is_running() else float(scroll_vertical)
		_return_tab = _current
	_stop()
	var previous_fold := _safe_top - header.position.y if scroll_vertical > 0 else 0.0
	search.refresh_hint()
	var found := false
	var entering: Array[Control] = []
	var rearranged := false
	for section: PanelContainer in sections.get_children():
		var title := section.get_node("Fields/Title") as Label
		var group := "%s %s" % [section.get_meta("keywords"), tr(title.text)]
		var any := false
		for row: Control in section.get_node("Fields/Rows").get_children():
			var show_row := row not in _unavailable
			if edited.button_pressed:
				show_row = show_row and _resets.has(row) and _resets[row].visible
			elif not terms.is_empty():
				var label: String = row.text if row is Button else row.get_node("Label").text
				var words := ("%s %s %s" % [group, row.get_meta("keywords"), tr(label)]).to_lower()
				for term in terms:
					if term not in words:
						show_row = false
						break
			elif row in %Equalizer.bands:
				show_row = %Equalizer.button_pressed
			if row.visible != show_row:
				rearranged = true
				if show_row:
					entering.append(row)
			row.visible = show_row
			any = any or show_row
		if any and not section.visible:
			entering.append(title)
		section.visible = any
		found = found or any
	%Empty/Message.text = "settings.unchanged" if edited.button_pressed else "settings.empty"
	%Empty.visible = not found
	if rearranged:
		_reflow_pending = true
		_rows.clear()
		if not found:
			entering.append(%Empty)
		_show_results(entering)
	if not filtering and _return_y >= 0:
		# Wait until the unfiltered rows have contributed to the scroll range.
		# Further typing or a direct section jump supersedes this return.
		var token := _revision
		await get_tree().process_frame
		if token != _revision:
			return
		var destination := _return_y
		_return_y = -1.0
		if is_visible_in_tree():
			_scroll_to(destination)
			# Instant scrolling selects its nearest stop synchronously. The
			# keyboard may have selected a different, equally visible section.
			_select(_return_tab)
		return
	scroll_vertical = 0
	if previous_fold > 0 and _motion.button_pressed and filtering:
		# A short result list resets the scroll bar in one frame. Ease the pinned
		# search back without deferring text edits or keyboard focus.
		_pin(previous_fold)
		_unfold = create_tween().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
		_unfold.tween_method(_pin, previous_fold, 0.0, 0.21)
	_current = -1
	_update_selection()

func _finish_results() -> void:
	if _results and _results.is_running():
		_results.custom_step(1.0)

func _show_results(entering: Array[Control]) -> void:
	_finish_results()
	if entering.is_empty() or not _motion.button_pressed or not is_visible_in_tree():
		return
	# Never flash an existing result as the query narrows.
	_results = create_tween().set_parallel().set_ease(Tween.EASE_OUT).set_trans(Tween.TRANS_CUBIC)
	for item in entering:
		_results.tween_property(item, "modulate:a", 1.0, 0.19).from(0.34)

func navigate(index: int) -> void:
	_revision += 1
	if edited.button_pressed or not search.text.is_empty() or _return_y >= 0:
		clear(true)
	# A second shortcut can arrive before the full list has been laid out.
	# Only the latest request should use the new scroll range.
	if _reflow_pending:
		var token := _revision
		await get_tree().process_frame
		if token != _revision or not is_visible_in_tree():
			return
		_reflow_pending = false
	_select(index)
	_scroll_to(_destination(index))

func move_focus(direction: int) -> bool:
	if _dragging:
		return false
	if %Empty.visible and search.has_focus():
		%Empty/All.grab_focus()
		return true
	return _rows.move_focus(direction, _current)

func _reveal_row(row: Control, index: int) -> void:
	# Keep the label, value and control together, including at either end.
	# Several key presses may land before the next scroll layout pass.
	var top: float = row.global_position.y - $Inset.global_position.y
	var bottom := top + row.size.y
	var margin := 24.0
	var y := clampf(scroll_vertical, bottom + margin - size.y, top - margin)
	_scroll_to(y)
	if index != _current:
		_select(index)

func _layout_changed() -> void:
	_reflow_pending = false
	# Collect safe places for the pinned search bar to meet the list. These
	# depend on font metrics, translation and which rows are available.
	_gaps.clear()
	var origin := sections.global_position.y - sections.position.y
	for section: Control in sections.get_children():
		if section.visible:
			_gaps.append(section.global_position.y - origin - sections.position.y)
			for row: Control in section.get_node("Fields/Rows").get_children():
				if row.visible:
					_gaps.append(row.global_position.y - origin - 13.0)
	_update_selection()

func _destination(index: int) -> float:
	if index == 0:
		return 0.0
	var available := maxf(0, bar.max_value - bar.page)
	var count := sections.get_child_count()
	var top: float = sections.get_child(index).position.y
	if index == count - 1:
		# The bottom padding can absorb a small offset on taller windows.
		# Keep the last action visible without cutting the first row in half.
		var last := minf(top, available)
		var padding: float = $Inset.get_theme_constant("margin_bottom") - 24.0
		for i in range(_gaps.size() - 1, -1, -1):
			var gap := _gaps[i]
			if gap <= last and last - gap <= minf(padding, last * 0.15):
				return gap
		return last
	# Meet the search bar at a section boundary whenever possible. Near the
	# end, leave room for the remaining stops and align to a complete row.
	var step := minf(size.y * 0.18, available / maxf(1.0, count - 1))
	var target := minf(top, available - step * (count - 1 - index))
	var best := target
	var tolerance := step * 0.46
	for gap in _gaps:
		var distance := absf(gap - target)
		if distance < tolerance:
			best = gap
			tolerance = distance
	return best

func _scroll_to(y: float) -> void:
	_stop()
	_target = clampf(y, 0, maxf(0, bar.max_value - bar.page))
	if scroll_vertical == roundi(_target):
		return
	if not _motion.button_pressed:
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
		var next := _current + direction
		var target: float = start + direction * step * event.factor
		# A single wheel notch follows the tabs on short lists. Preserve fine
		# trackpad deltas and free scrolling between stops.
		if is_equal_approx(event.factor, 1.0) and _current >= 0 and next >= 0 and next < sections.get_child_count() \
				and _return_y < 0 and absf(start - _destination(_current)) < 1.0:
			var stop := _destination(next)
			# Snap a whole category while keeping at least one row in view.
			if absf(stop - start) <= size.y - 80.0:
				target = stop
		_scroll_to(target)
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
	header.position.y = _safe_top - shift
	_shadow.modulate.a = smoothstep(0.0, sections.position.y, shift)

func _update_selection(y := -1.0) -> void:
	if not is_visible_in_tree():
		return
	if y < 0:
		if _current >= 0 and (_return_y >= 0 or bar.max_value <= bar.page or (_jump and _jump.is_running())):
			return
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
	if index == _hovered or not is_instance_valid(_motion) or not _motion.is_inside_tree():
		return
	_hovered = index
	_emphasize()

func _emphasize() -> void:
	var filtering := edited.button_pressed or not search.text.is_empty()
	var animate: bool = _motion.button_pressed and is_visible_in_tree() and not %Empty.visible
	for section: Control in sections.get_children():
		var index := section.get_index()
		section.emphasize(index == _current, filtering or index == _hovered, animate)

func _select(index: int) -> void:
	_current = index
	section_selected.emit(tabs.get_child_count() if edited.button_pressed else index)
	var first: Control = %Empty/All if %Empty.visible else _rows.first(index)
	search.focus_next = search.get_path_to(first) if first else NodePath()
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
	_indicator.move_to(selected.position.x, selected.size.x, _motion.button_pressed)
