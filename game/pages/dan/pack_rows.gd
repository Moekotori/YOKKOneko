extends "res://pages/dan/card_window.gd"
## A retained card handles the same package until it scrolls beyond both buffer rows.

signal requested(id: int)
signal selected(index: int)
var selection := -1
var _total := 0

func _ready() -> void:
	build(preload("res://pages/dan/pack_row.tscn"))
	picked.connect(_choose)
	for item in _cards:
		item.requested.connect(_request.bind(item))

func seek(top: float) -> void:
	_drag.cancel()
	_scroll.seek(clampf(top, 0.0, _last_top))
	_update()

func load_list(count: int, focus: int, motion: bool) -> void:
	_total = count
	selection = clampi(focus, 0, count - 1) if count else -1
	populate(count, selection, motion)
	selected.emit(selection)

func _choose(index: int) -> void:
	if index != selection:
		selection = index
		reveal(index, false)
		selected.emit(index)

func handle(event: InputEventKey) -> bool:
	if not _total:
		return false
	match event.keycode:
		KEY_UP, KEY_DOWN, KEY_PAGEUP, KEY_PAGEDOWN:
			var step := PAGE_SIZE if event.keycode in [KEY_PAGEUP, KEY_PAGEDOWN] else 1
			if event.keycode in [KEY_UP, KEY_PAGEUP]:
				step = -step
			_choose(clampi(keyboard_row(selection, step), 0, _total - 1))
		KEY_HOME, KEY_END:
			load_list(_total, 0 if event.keycode == KEY_HOME else _total - 1, _motion)
		_:
			return false
	return true

func _request(id: int, item: BaseButton) -> void:
	if can_activate(item):
		requested.emit(id)

func show_window(first: int, items: Array, series: String) -> void:
	for item in _cards:
		if item.visible and (item.row < first or item.row >= first + items.size()):
			item.hide()
	for i in items.size():
		var index := first + i
		var item := _cards[index % POOL]
		item.present(items[i], series, index, index == selection, _motion)
		item.place(Vector2(0, (index - _scroll.cursor) * PITCH), HEIGHT, 1.0, false, 0, false, true)

func update_state(states: Dictionary, saved: Dictionary) -> void:
	for item in _cards:
		if item.visible:
			item.update_state(states, saved)
