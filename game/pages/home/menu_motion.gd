extends RefCounted
## One track owns the menu's entrance and listening mode, including interrupted reveals.

var _menu: Control
var _logo: Control
var _cursor: Control
var _player: Control
var _edges: Array[Control]
var _rest: Dictionary
var _travel: Tween
var _enabled := true

func _init(menu: Control, player: Control, edges: Array[Control]) -> void:
	_menu = menu
	_logo = menu.get_node("Logo")
	_cursor = menu.get_node("Cursor")
	_player = player
	_edges = edges
	for part in menu.get_children():
		_rest[part] = part.position
	_logo.listening_changed.connect(_toggle)
	menu.hidden.connect(settle)

func enable(value: bool) -> void:
	_enabled = value
	if not value:
		settle()

func settle() -> void:
	if _travel:
		_travel.kill()
		_travel = null
	_logo.position = _rest[_logo] + Vector2(0, 165 if _logo.listening else 0)
	_logo.modulate.a = 1.0
	_player.modulate.a = 1.0
	for part in _menu.entries + [_cursor] + _edges:
		part.visible = not _logo.listening
		part.modulate.a = float(part.visible)
		if _rest.has(part):
			part.position.x = _rest[part].x - (22.0 if _logo.listening else 0.0)

func enter(duration: float) -> void:
	_logo.expand()
	settle()
	if not _enabled or duration <= 0.0:
		return
	_logo.position.x -= 28.0
	_logo.modulate.a = 0.0
	_player.modulate.a = 0.0
	for part in _menu.entries + [_cursor]:
		part.position.x -= 36.0
		part.modulate.a = 0.0
	for edge in _edges:
		edge.modulate.a = 0.0
	_play(duration, true)

func _toggle() -> void:
	if not _enabled:
		settle()
		return
	_play(0.23 if _logo.listening else 0.29, false)

func _play(duration: float, intro: bool) -> void:
	var reversing := _travel and _travel.is_running()
	if _travel:
		_travel.kill()
	var closing: bool = _logo.listening
	var target := 0.0 if closing else 1.0
	var destination: Vector2 = _rest[_logo] + Vector2(0, 165 if closing else 0)
	_travel = _menu.create_tween().set_parallel().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
	var move := _travel.tween_property(_logo, "position", destination, duration)
	if closing:
		move.set_trans(Tween.TRANS_SINE).set_ease(Tween.EASE_IN_OUT)
	_travel.tween_property(_logo, "modulate:a", 1.0, duration * 0.62)
	_travel.tween_property(_player, "modulate:a", 1.0, duration * 0.62).set_delay(duration * 0.22 if intro else 0.0)
	for edge in _edges:
		edge.show()
		_travel.tween_property(edge, "modulate:a", target, duration * 0.72)
	for part in _menu.entries + [_cursor]:
		var row: Button = _menu.selected_entry if part == _cursor else part
		var order: int = _menu.entries.find(row)
		var delay := duration * ((0.0 if closing else 0.14) + 0.08 * order) if not reversing else 0.0
		var x: float = _rest[part].x - (22.0 if closing else 0.0)
		part.show()
		_travel.tween_property(part, "position:x", x, duration * 0.82).set_delay(delay)
		_travel.tween_property(part, "modulate:a", target, duration * 0.56).set_delay(delay)
	if closing:
		_travel.finished.connect(_hide_rows)

func _hide_rows() -> void:
	for part in _menu.entries + [_cursor] + _edges:
		part.hide()
