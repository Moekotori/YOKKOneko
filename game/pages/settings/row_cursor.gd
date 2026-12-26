extends Node2D
## One highlight in the scrolling content. It follows the list for free and
## never changes a control's bounds, input area or accessibility semantics.
signal focused(row: Control, section: int)
var _wash := StyleBoxFlat.new()
var _left := 0.0
var _width := 0.0

class Entry:
	var row: Control
	var field: Control
	var section: int

	func available() -> bool:
		return row.is_visible_in_tree() and field.focus_mode == Control.FOCUS_ALL \
			and not (field is BaseButton and field.disabled)

var _entries: Array[Entry] = []
var _current: Entry
var _held: Entry
var _slide: Tween
var _height := 0.0:
	set(value):
		_height = value
		queue_redraw()

func _ready() -> void:
	_wash.set_corner_radius_all(15)
	_wash.bg_color = Color(0.21, 0.45, 1.0, 0.065)
	get_viewport().gui_focus_changed.connect(_focus_changed)
	%Motion.toggled.connect(_motion_changed)

func register(row: Control, section: int) -> void:
	var entry := Entry.new()
	entry.row = row
	entry.section = section
	if row is BaseButton:
		entry.field = row
	else:
		for child in row.get_children():
			if child is BaseButton or child is Slider:
				entry.field = child
				break
	if not entry.field:
		return
	_entries.append(entry)
	row.mouse_entered.connect(_point.bind(entry))
	row.mouse_exited.connect(_leave.bind(entry))
	if entry.field is Slider:
		entry.field.drag_started.connect(_hold.bind(entry))
		entry.field.drag_ended.connect(_release.bind(entry))

func first(section: int) -> Control:
	var fallback: Control
	for entry in _entries:
		if entry.available():
			if entry.section == section:
				return entry.field
			if not fallback:
				fallback = entry.field
	return fallback

func move_focus(direction: int, section: int) -> bool:
	var owner := get_viewport().gui_get_focus_owner()
	if owner == %Search:
		var next := first(section)
		if not next:
			return false
		if direction < 0:
			for i in range(_entries.size() - 1, -1, -1):
				if _entries[i].available() and _entries[i].section == section:
					next = _entries[i].field
					break
		next.grab_focus()
		return true
	var entry := _find(owner)
	if not entry:
		return false
	var index := _entries.find(entry) + direction
	while index >= 0 and index < _entries.size():
		var target := _entries[index]
		if target.available():
			target.field.grab_focus()
			return true
		index += direction
	%Search.grab_focus()
	return true

func _find(control: Control) -> Entry:
	if control:
		for entry in _entries:
			if entry.row == control or entry.row.is_ancestor_of(control):
				return entry
	return null

func _focus_changed(control: Control) -> void:
	if not is_visible_in_tree() or _held:
		return
	var entry := _find(control)
	if entry and control.has_focus(true):
		focused.emit(entry.row, entry.section)
	_aim(entry)

func _hold(entry: Entry) -> void:
	_held = entry
	_aim(entry)

func _release(_changed: bool, entry: Entry) -> void:
	_held = null
	if not entry.row.get_global_rect().has_point(get_global_mouse_position()):
		_leave(entry)

func _point(entry: Entry) -> void:
	if not _held and entry.available():
		_aim(entry)

func _leave(entry: Entry) -> void:
	if entry == _current and not _held and is_inside_tree():
		var focus := get_viewport().gui_get_focus_owner()
		_aim(_find(focus) if focus and focus.has_focus(true) else null)

func _aim(entry: Entry) -> void:
	# The keyboard has individual hover and focus styles for each key.
	if entry and entry.row == %KeyRow:
		entry = null
	if entry == _current:
		return
	_current = entry
	if _slide:
		_slide.kill()
	var motion: bool = %Motion.button_pressed and is_visible_in_tree()
	if not entry:
		if motion:
			_slide = create_tween()
			_slide.tween_property(self, "modulate:a", 0.0, 0.12)
		else:
			modulate.a = 0.0
		return
	_left = entry.row.global_position.x - global_position.x - 13.0
	_width = entry.row.size.x + 26.0
	var y := entry.row.global_position.y - (get_parent() as Control).global_position.y - 5.0
	var height := entry.row.size.y + 10.0
	if not motion or modulate.a < 0.05 or absf(position.y - y) > 260.0:
		position.y = y
		_height = height
		modulate.a = 0.0 if motion else 1.0
	if motion:
		_slide = create_tween().set_parallel().set_trans(Tween.TRANS_QUART).set_ease(Tween.EASE_OUT)
		_slide.tween_property(self, "position:y", y, 0.15)
		_slide.tween_property(self, "_height", height, 0.15)
		_slide.tween_property(self, "modulate:a", 1.0, 0.17)

func _motion_changed(enabled: bool) -> void:
	if not enabled and _slide and _slide.is_running():
		_slide.custom_step(1.0)

func clear() -> void:
	if _slide:
		_slide.kill()
	_held = null
	_current = null
	modulate.a = 0.0

func _draw() -> void:
	if _height <= 0.0:
		return
	draw_style_box(_wash, Rect2(_left, 0, _width, _height))
