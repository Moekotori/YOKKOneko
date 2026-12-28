extends SceneTree
## Native single-choice fields and menus use the same selection and placement cues.

const Choice := preload("res://components/dropdown/field.tscn")
const Menu := preload("res://components/dropdown/menu.tres")
var _errors := 0
var _picked: Array[int] = []

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, message: String) -> void:
	if not ok:
		_errors += 1
		push_error(message)

func _click(point: Vector2) -> void:
	for down in [true, false]:
		var event := InputEventMouseButton.new()
		event.button_index = MOUSE_BUTTON_LEFT
		event.position = point
		event.pressed = down
		root.push_input(event, true)

func _key(code: Key) -> void:
	for down in [true, false]:
		var event := InputEventKey.new()
		event.keycode = code
		event.pressed = down
		root.push_input(event, true)

func _run() -> void:
	TranslationServer.set_locale("zh_CN")
	var list := preload("res://pages/dan/course_list.tscn").instantiate()
	list.theme = preload("res://pages/song_select/theme.tres")
	root.add_child(list)
	list.enable(PackedStringArray(["REFORM", "LN Dan v2", "Malody Extra v2"]))
	var series: OptionButton = list.get_node("Filters/Series")
	series.select(1)
	series.set_item_disabled(2, true)
	series.item_selected.connect(func(i: int) -> void: _picked.append(i))
	await process_frame
	await process_frame
	var popup := series.get_popup()
	_click(series.get_global_rect().get_center())
	await process_frame
	_check(popup.visible and popup.theme == Menu and _picked.is_empty(), "Opening must not choose an item")
	_check(popup.is_item_checked(1) and popup.get_focused_item() == 1, "Start at the current series")
	_key(KEY_DOWN)
	_check(popup.get_focused_item() == 3 and series.selected == 1, "Skip disabled rows without changing selection")
	_key(KEY_ESCAPE)
	await process_frame
	_check(not popup.visible and _picked.is_empty() and series.selected == 1, "Escape preserves the series")
	_click(series.get_global_rect().get_center())
	await process_frame
	_key(KEY_DOWN)
	_key(KEY_ENTER)
	await process_frame
	_check(not popup.visible and series.selected == 3 and _picked == [3], "Commit the new series exactly once")
	_click(series.get_global_rect().get_center())
	await process_frame
	_click(Vector2(popup.position) + Vector2(popup.size) * Vector2(0.5, 0.375))
	await process_frame
	_check(not popup.visible and series.selected == 1 and _picked == [3, 1], "Pointer picks the same item as its label")
	_click(series.get_global_rect().get_center())
	await process_frame
	_click(Vector2(20, 440))
	await process_frame
	_check(not popup.visible and _picked == [3, 1], "Clicking outside only dismisses")
	list.free()

	var field: OptionButton = Choice.instantiate()
	field.fit_to_longest_item = false
	field.size = Vector2(300, 50)
	root.add_child(field)
	for i in 36:
		field.add_item("Device %02d" % i, 100 + i)
	field.select(30)
	popup = field.get_popup()
	for resolution in [Vector2i(2560, 1440), Vector2i(1280, 720)]:
		root.size = resolution
		await process_frame
		var screen := root.get_visible_rect()
		for y in [15.0, screen.size.y * 0.5, screen.size.y - 70]:
			field.position = Vector2(screen.end.x - field.size.x - 25, y)
			var button := field.get_global_rect()
			_click(button.get_center())
			await process_frame
			var menu := Rect2(popup.position, popup.size)
			_check(popup.visible and screen.encloses(menu) and not button.intersects(menu),
					"Keep a long menu on screen and clear of its button at %s, %s" % [resolution, y])
			_check(menu.size.x >= button.size.x and popup.get_focused_item() == 30, "Reveal the selected device")
			_key(KEY_ESCAPE)
			await process_frame
	_check(field.get_selected_id() == 130, "Resizing and cancellation preserve IDs")
	field.free()

	var mirrors := preload("res://pages/downloads/mirror_picker.tscn").instantiate()
	mirrors.position = Vector2(1200, 900)
	root.add_child(mirrors)
	mirrors.configure(PackedStringArray(["A", "B", "C"]), "B")
	mirrors.chosen.connect(mirrors.present)
	_click(mirrors.get_global_rect().get_center())
	await process_frame
	popup = mirrors.get_popup()
	_check(popup.theme == Menu and popup.get_focused_item() == 2, "Focus the checked mirror")
	_check(popup.position.y + popup.size.y < mirrors.position.y, "Prefer opening above the footer")
	_key(KEY_DOWN)
	_key(KEY_ENTER)
	await process_frame
	_check(not popup.visible and popup.is_item_checked(3) and not popup.is_item_checked(2), "Switch mirror")
	mirrors.free()
	print("Dropdown checks: ", _errors, " errors")
	quit(int(_errors > 0))
