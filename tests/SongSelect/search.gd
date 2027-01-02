extends SceneTree
## Exercise text input and selection reuse against the offline picker.

class Catalog extends "res://dev/song_select_preview.gd":
	var requests := PackedStringArray()
	var details := 0
	var prefer_best := false

	func Filter(text: String, keys: int, shelf: int, order: int, selected: int, pack := -1, kind := 0,
			chart := -1, prefer := false) -> void:
		prefer_best = prefer
		requests.append(text)
		super.Filter(text, keys, shelf, order, selected, pack, kind, chart, prefer)

	func RequestDetails(_index: int) -> void:
		details += 1

var _errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, message: String) -> void:
	if not ok:
		push_error(message)
		_errors += 1

func _edit(query: LineEdit, value: String) -> void:
	query.text = value
	query.text_changed.emit(value)

func _run() -> void:
	root.size = Vector2i(2560, 1440)
	var demo := preload("res://dev/song_select_preview.tscn").instantiate()
	demo.set_script(Catalog)
	root.add_child(demo)
	await process_frame
	var page := demo.get_node("Select")
	var query: LineEdit = page.bars.query
	var initial: int = page._chart.index
	var details: int = demo.details
	var starts: Array[int] = []
	page.chosen.connect(func(id: int, _chart: Dictionary) -> void: starts.append(id))
	demo.requests.clear()
	query.grab_focus()
	for text in ["b", "bl", "blu", "blue"]:
		_edit(query, text)
	_check(demo.requests.is_empty() and page._busy(), "An input burst must queue a single search")
	await process_frame
	_check(demo.requests == PackedStringArray(["blue"]) and page._count == 1 and not page._busy(),
			"Use the final text without waiting for the range timer")
	_check(demo.prefer_best, "Typing should prioritise the best search matches")
	page._filter()
	_check(not demo.prefer_best, "Refreshing filters should preserve an explicit selection")
	_check(page._chart.index == initial and demo.details == details and page.bars.search._count == 1,
			"Narrowing around the same chart must only update the list and result count")
	_edit(query, "bl")
	await process_frame
	_check(page._count > 1 and page._chart.index == initial and page.bars.search._count == page._count,
			"Backspace must expand the results without dropping the selected difficulty")
	demo.requests.clear()
	_edit(query, "waterfall")
	page._confirm()
	await process_frame
	_check(starts == [40] and demo.prefer_best and demo.requests == PackedStringArray(["waterfall"]),
			"Enter must flush exactly once and confirm the new chart")
	demo.requests.clear()
	_edit(query, "blue")
	page.park()
	await process_frame
	_check(demo.requests.is_empty(), "Leaving the picker must cancel queued typing")
	print("Text search checks: ", _errors, " errors")
	quit(int(_errors != 0))
