extends HBoxContainer
## Page-local thumbnails share the grid cache. Moving through them never starts a new search.
signal browse(slot: int)
signal return_to_pack
const Style := preload("res://pages/downloads/style.gd")
const Sleeve := preload("res://pages/downloads/sleeve.gd")
const CAPACITY := 7
var _entries: Array[Dictionary] = []
var _current := -1
var _start := 0
var _motion := false
var _pack: Dictionary

func _ready() -> void:
	$Previous.pressed.connect(step.bind(-1))
	$Next.pressed.connect(step.bind(1))
	$Previous.draw.connect(Style.chevron.bind($Previous, -1))
	$Next.draw.connect(Style.chevron.bind($Next, 1))
	$Pack.pressed.connect(return_to_pack.emit)
	for position in CAPACITY:
		var button := BaseButton.new()
		button.focus_mode = FOCUS_ALL
		button.mouse_default_cursor_shape = CURSOR_POINTING_HAND
		button.custom_minimum_size = Vector2(105, 68)
		button.size_flags_vertical = SIZE_SHRINK_CENTER
		var art := Sleeve.new()
		art.mouse_filter = MOUSE_FILTER_IGNORE
		button.add_child(art)
		art.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
		button.pressed.connect(_activate.bind(position))
		for event in [button.mouse_entered, button.mouse_exited, button.focus_entered, button.focus_exited]:
			event.connect(_light.bind(button, position))
		button.draw.connect(_marker.bind(button, position))
		$Tiles.add_child(button)

func present(entries: Array[Dictionary], slot: int, motion: bool) -> void:
	_pack = {}
	$Pack.hide()
	$Tiles.show()
	_entries = entries
	_motion = motion
	_current = _entries.find_custom(func(item: Dictionary) -> bool: return item.slot == slot)
	visible = _current >= 0 and _entries.size() > 1
	_start = clampi(_current - CAPACITY / 2, 0, maxi(_entries.size() - CAPACITY, 0))
	for arrow in [$Previous, $Next]:
		arrow.motion = motion
	$Previous.disabled = _current <= 0
	$Next.disabled = _current >= _entries.size() - 1
	for i in CAPACITY:
		var tile := $Tiles.get_child(i) as BaseButton
		tile.visible = visible and _start + i < entries.size()
		var art := tile.get_child(0) as Sleeve
		if not tile.visible:
			art.present("")
			continue
		var entry := entries[_start + i]
		art.present(entry.title, entry.art, false, entry.tag)
		tile.tooltip_text = entry.title
		tile.accessibility_name = entry.title
		_light(tile, i)

func present_pack(context: Dictionary) -> void:
	_pack = context
	$Tiles.hide()
	$Previous.disabled = context.previous < 0
	$Next.disabled = context.next < 0
	$Pack.present(context)
	show()

func thumbnail(slot: int, texture: Texture2D) -> void:
	for i in _entries.size():
		var item := _entries[i]
		if item.slot == slot:
			item.art = texture
			if i >= _start and i < _start + CAPACITY:
				$Tiles.get_child(i - _start).get_child(0).present(item.title, texture, _motion, item.tag)
			return

func clear() -> void:
	present([], -1, false)

func _light(tile: BaseButton, i: int) -> void:
	var hot := i + _start == _current or tile.is_hovered() or tile.has_focus(true)
	tile.get_child(0).modulate = Color.WHITE if hot else Color("bec1d9a0")
	tile.queue_redraw()

func _marker(tile: BaseButton, i: int) -> void:
	if i + _start != _current and not tile.has_focus(true):
		return
	var line := Style.ACCENT if i + _start == _current else Color.WHITE
	var y := tile.size.y + 7
	tile.draw_line(Vector2(0, y), Vector2(tile.size.x - 12, y), Color(line, 0.2), 9, true)
	tile.draw_line(Vector2(0, y), Vector2(tile.size.x - 12, y), line, 3, true)

func _activate(position: int) -> void:
	var row := _start + position
	if row != _current and row < _entries.size():
		browse.emit(_entries[row].slot)

func step(delta: int) -> bool:
	if not visible:
		return false
	if not _pack.is_empty():
		if not ($Previous.disabled if delta < 0 else $Next.disabled):
			$Previous.disabled = true
			$Next.disabled = true
			$Pack.loading()
			browse.emit(_pack.previous if delta < 0 else _pack.next)
		return true
	var destination := _current + delta
	if destination >= 0 and destination < _entries.size():
		browse.emit(_entries[destination].slot)
	return true
