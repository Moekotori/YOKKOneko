extends RefCounted
## Design coordinates within the safe result sheet. The scene defines all
## defaults. Only presentation settings are ever written to this file.
const FILE := "user://result-layout.cfg"
var enabled := false
var _canvas: Control
var items: Array[Control] = []
var _defaults: Dictionary
var _saved: Dictionary

func _init(canvas: Control) -> void:
	_canvas = canvas
	for child: Control in canvas.get_children():
		items.append(child)
		_defaults[child.name] = Vector3(child.position.x, child.position.y, 1.0)
	var config := ConfigFile.new()
	if config.load(FILE) == OK and _supported(config.get_value("result", "version", 0)):
		var flag: Variant = config.get_value("result", "enabled", false)
		enabled = flag is bool and flag
		for item: Control in items:
			var state: Variant = config.get_value("layout", item.name, _defaults[item.name])
			if state is Vector3 and state.is_finite():
				place(item, Vector2(state.x, state.y), absf(state.z))
				item.visible = state.z > 0
		if visible_count() == 0:
			reset()
	_saved = _snapshot()

func _supported(version: Variant) -> bool:
	return version is int and version == 1

func _snapshot() -> Dictionary:
	var snapshot := {}
	for item in items:
		snapshot[item.name] = Vector3(item.position.x, item.position.y, item.scale.x * (1 if item.visible else -1))
	return snapshot

func fits_columns(left_end: float, right_start: float) -> bool:
	var left := false
	var right := false
	for item in items:
		if not item.visible:
			continue
		if item.position.x + item.size.x * item.scale.x <= left_end:
			left = true
		elif item.position.x >= right_start:
			right = true
		else:
			return false
	return left and right

func visible_count() -> int:
	var count := 0
	for item in items:
		if item.visible:
			count += 1
	return count

func place(item: Control, pos: Vector2, zoom: float) -> void:
	var limit := minf(1.8, minf(_canvas.size.x / item.size.x, _canvas.size.y / item.size.y))
	item.scale = Vector2.ONE * clampf(zoom, 0.55, limit)
	item.position = pos.clamp(Vector2.ZERO, (_canvas.size - item.size * item.scale).max(Vector2.ZERO))

func reset() -> void:
	_restore(_defaults)

func cancel() -> void:
	_restore(_saved)

func _restore(source: Dictionary) -> void:
	for item in items:
		var state: Vector3 = source[item.name]
		item.visible = state.z > 0
		place(item, Vector2(state.x, state.y), absf(state.z))

func save(active: bool) -> Error:
	var config := ConfigFile.new()
	config.set_value("result", "version", 1)
	config.set_value("result", "enabled", active)
	var snapshot := _snapshot()
	for key: StringName in snapshot:
		config.set_value("layout", key, snapshot[key])
	var error := config.save(FILE)
	if error == OK:
		enabled = active
		_saved = snapshot
	return error
