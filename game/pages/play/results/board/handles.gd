extends Control
## All edits are relative to the result canvas, so the same gestures work
## after the outer overlay scales to desktop, tablet or phone safe areas.
signal selection_changed
const Layout := preload("res://pages/play/results/board/layout.gd")
var layout: Layout
var selected := 0
var _owner := -1
var _origin := Vector2.ZERO
var _start: Rect2
var _scaling := false

func choose(index: int) -> void:
	selected = index
	_owner = -1
	_refresh()

func _refresh() -> void:
	queue_redraw()
	selection_changed.emit()

func _bounds(index: int) -> Rect2:
	var tile := layout.items[index]
	return Rect2(tile.position, tile.size * tile.scale)

func _draw() -> void:
	if not layout:
		return
	for i in layout.items.size():
		if not layout.items[i].visible:
			continue
		draw_rect(_bounds(i).grow(-1), Color("c6c8f448"), false, 1.5)
	if layout.items[selected].visible:
		var active := _bounds(selected)
		draw_rect(active, Color("fe91b6"), false, 3)
		draw_rect(Rect2(active.end - Vector2(22, 22), Vector2(22, 22)), Color("fe91b6"))

func adjust(step: float) -> void:
	var item := layout.items[selected]
	layout.place(item, item.position, item.scale.x + step)
	_refresh()

func toggle() -> void:
	var item := layout.items[selected]
	if item.visible and layout.visible_count() == 1:
		return
	item.visible = not item.visible
	_refresh()

func handle(event: InputEventKey) -> bool:
	var delta := Vector2.ZERO
	match event.keycode:
		KEY_LEFT: delta.x = -1
		KEY_RIGHT: delta.x = 1
		KEY_UP: delta.y = -1
		KEY_DOWN: delta.y = 1
		KEY_PAGEUP, KEY_PAGEDOWN:
			choose(posmod(selected + (1 if event.keycode == KEY_PAGEDOWN else -1), layout.items.size()))
		KEY_MINUS, KEY_KP_SUBTRACT: adjust(-0.05)
		KEY_EQUAL, KEY_PLUS, KEY_KP_ADD: adjust(0.05)
		KEY_DELETE:
			if not event.echo:
				toggle()
		_:
			return false
	if delta != Vector2.ZERO:
		var item := layout.items[selected]
		layout.place(item, item.position + delta * (16 if event.shift_pressed else 2), item.scale.x)
		_refresh()
	return true

func _press(point: Vector2, owner: int, down: bool) -> void:
	if not down:
		if owner == _owner:
			_owner = -1
		return
	if _owner >= 0:
		return
	var target := -1
	if layout.items[selected].visible and _bounds(selected).has_point(point):
		target = selected
	else:
		for i in range(layout.items.size() - 1, -1, -1):
			if layout.items[i].visible and _bounds(i).has_point(point):
				target = i
				break
	if target < 0:
		return
	choose(target)
	_owner = owner
	_origin = point
	_start = _bounds(selected)
	_scaling = (_start.end - point).length() < 42.0
	grab_focus()

func _shift(point: Vector2, owner: int) -> void:
	if owner != _owner:
		return
	var item := layout.items[selected]
	var delta := point - _origin
	if _scaling:
		var amount := (_start.size + delta).dot(item.size) / item.size.length_squared()
		layout.place(item, _start.position, snappedf(amount, 0.01))
	else:
		layout.place(item, (_start.position + delta).snapped(Vector2(4, 4)), item.scale.x)
	_refresh()

func _gui_input(event: InputEvent) -> void:
	if event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT:
		_press(event.position, 0, event.pressed)
	elif event is InputEventMouseMotion and _owner == 0:
		_shift(event.position, 0)
	elif event is InputEventScreenTouch:
		_press(event.position, event.index + 1, event.pressed)
	elif event is InputEventScreenDrag:
		_shift(event.position, event.index + 1)
	else:
		return
	accept_event()

func _notification(what: int) -> void:
	if what == NOTIFICATION_VISIBILITY_CHANGED or what == NOTIFICATION_APPLICATION_FOCUS_OUT:
		_owner = -1
