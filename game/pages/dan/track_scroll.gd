extends Control
## Scroll the whole setlist as one surface. Offsets and the scrollbar use rows.

signal browsed

var _scroll := preload("res://components/row_scroll.gd").new()
var _drag := preload("res://pages/song_select/carousel_drag.gd").new()
var _motion := true
var _last_top := 0
var _visible_rows := 1

func _ready() -> void:
	_drag.dragged.connect(_dragged)
	_drag.released.connect(_settle)
	$Bar.value_changed.connect(_seek)
	clear()

func clear() -> void:
	_drag.cancel()
	_last_top = 0
	$Bar.hide()
	_scroll.seek(0)
	_update()

func populate(count: int, focus: int, motion: bool) -> void:
	_motion = motion
	_scroll.pitch = $List.get_child(0).custom_minimum_size.y + $List.get_theme_constant("separation")
	_visible_rows = maxi(1, floori(size.y / _scroll.pitch))
	_last_top = maxi(0, count - _visible_rows)
	$Bar.visible = _last_top > 0
	$Bar.max_value = count
	$Bar.page = mini(count, _visible_rows)
	$List.offset_right = -$Bar.get_combined_minimum_size().x if $Bar.visible else 0.0
	_scroll.seek(maxi(0, focus - _visible_rows + 1))
	_update()

func reveal(row: int) -> void:
	_drag.cancel()
	_scroll.move_to(clampi(roundi(_scroll.target), row - _visible_rows + 1, row))
	_update()

func suppress_click() -> bool:
	return _drag.suppress_click

func _input(event: InputEvent) -> void:
	if not is_visible_in_tree():
		return
	if event is InputEventPanGesture or (event is InputEventMouseButton and event.pressed
			and event.button_index in [MOUSE_BUTTON_WHEEL_UP, MOUSE_BUTTON_WHEEL_DOWN]):
		if get_global_rect().has_point(event.position):
			_drag.cancel()
			browsed.emit()
			if event is InputEventPanGesture:
				_scroll.drag(-event.delta.y * _scroll.pitch * 0.25, _last_top + 1)
			else:
				var direction := 1 if event.button_index == MOUSE_BUTTON_WHEEL_DOWN else -1
				_scroll.wheel(direction * (event.factor if event.factor > 0 else 1.0), _last_top + 1)
			_update()
			get_viewport().set_input_as_handled()
		return
	if event.is_pressed() and (event is InputEventScreenTouch or
			(event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT)):
		if get_global_rect().has_point(event.position):
			_scroll.stop()
			_update()
			if $Bar.visible and $Bar.get_global_rect().has_point(event.position):
				return
	_drag.handle(event, self, _motion)

func _notification(what: int) -> void:
	if what in [NOTIFICATION_WM_WINDOW_FOCUS_OUT, NOTIFICATION_APPLICATION_FOCUS_OUT,
			NOTIFICATION_APPLICATION_PAUSED, NOTIFICATION_DISABLED] \
			or (what == NOTIFICATION_VISIBILITY_CHANGED and not is_visible_in_tree()):
		_drag.cancel()
		_scroll.stop()
		browsed.emit()
		set_process(false)

func _dragged(pixels: float) -> void:
	browsed.emit()
	_scroll.drag(pixels / get_global_transform().get_scale().y, _last_top + 1)
	_update()

func _settle(flick: int) -> void:
	_scroll.release(flick)
	_update()

func _seek(value: float) -> void:
	browsed.emit()
	_scroll.seek(value)
	_update()

func _process(delta: float) -> void:
	_scroll.advance(delta)
	_update()

func _update() -> void:
	if not _motion:
		_scroll.snap()
	$List.position.y = -_scroll.cursor * _scroll.pitch
	$Bar.set_value_no_signal(_scroll.cursor)
	set_process(_scroll.moving())
