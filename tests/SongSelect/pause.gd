extends SceneTree
## Exercise the actual pause controls with in-memory settings and no audio device.

var _errors := 0
var _saved := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, what: String) -> void:
	if not ok:
		_errors += 1
		push_error(what)

func _mouse(control: Control, down: bool, fraction := 0.5) -> void:
	var event := InputEventMouseButton.new()
	event.button_index = MOUSE_BUTTON_LEFT
	event.pressed = down
	event.position = control.get_global_transform_with_canvas() * (control.size * Vector2(fraction, 0.5))
	root.push_input(event, true)

func _click(control: Control, fraction := 0.5) -> void:
	_mouse(control, true, fraction)
	_mouse(control, false, fraction)

func _run() -> void:
	root.mode = Window.MODE_WINDOWED
	root.size = Vector2i(2560, 1440)
	var scene := preload("res://dev/pause_preview.tscn").instantiate()
	root.add_child(scene)
	var menu := scene.get_node("PauseMenu")
	var slider: HSlider = menu.get_node("%CountIn")
	menu.preparation_changed.connect(func(ms: int) -> void: _saved = ms)
	await process_frame
	await process_frame
	_check(slider.value == 1500 and _saved == 0, "opening does not edit the delay")
	_check(not menu.get_node("%Hint").visible, "no regrip tip without a held note")
	_click(slider, 0.99)
	_check(_saved == 5000 and slider.get_node("Row/More").disabled, "upper limit")
	_click(slider.get_node("Row/Less"))
	_check(_saved == 4500, "half-second step")
	_mouse(slider, true, 0.85)
	var move := InputEventMouseMotion.new()
	move.button_mask = MOUSE_BUTTON_MASK_LEFT
	move.position = slider.get_global_transform_with_canvas() * (slider.size * Vector2(0.01, 0.5))
	root.push_input(move, true)
	_mouse(slider, false, 0.01)
	_check(_saved == 500 and slider.get_node("Row/Less").disabled, "drag to lower limit")
	_click(slider.get_node("Row/Trailing/Reset"))
	_check(_saved == 1500, "restore default")
	var speed := menu.get_node("%Speed")
	_click(speed.get_node("%More"))
	_check(speed.get_node("%Value").text == "9.00", "shared scroll control")
	var panel := scene.get_node("OffsetPanel")
	_click(menu.get_node("%Offset"))
	await process_frame
	_check(panel.visible and not menu.can_process() and panel.get_node("%Suggest").visible, "Pause shows a correction")
	_click(panel.get_node("%Suggest"))
	_check(panel.get_node("%Total").text == "+14 ms", "Preview suggested offset")
	_click(panel.get_node("%Apply"))
	_check(not panel.visible and menu.can_process() and menu.get_node("%Offset").text.contains("+14"), "Return to pause")
	var picker: Control = menu.skin_picker
	_click(menu.get_node("%Options"))
	_check(picker.visible and not speed.is_visible_in_tree(), "switch skin without leaving pause")
	var list: ItemList = picker.get_node("List")
	list.select(1)
	list.item_selected.emit(1)
	_click(picker.get_node("Apply"))
	_check(not picker.visible and speed.is_visible_in_tree(), "return to pause after apply")
	_click(menu.get_node("%Options"))
	_check(list.is_selected(1) and picker.get_node("Apply").disabled, "active skin restored")
	_click(picker.get_node("Back"))
	menu.dismiss()
	_check(menu.get_node("Backdrop").texture == null, "release cover")
	var snapshot := {"title": "Test", "artist": "", "keys": 7, "version": "Expert", "watch": true,
		"player": "Player", "automatic": false, "at": -500, "end": 12000}
	menu.present(snapshot, null, {}, 2500, "", false)
	_check(not menu.get_node("%Offset").visible, "Replay hides offset control")
	_check(menu.get_node("%Options").caption == "studio.speed" and slider.value == 2500 and _saved == 1500,
		"replay and saved duration")
	snapshot.watch = false
	snapshot.holding = true
	snapshot.title = "Waterfall (Extended Mix) Another Very Long Song Title Test"
	menu.present(snapshot, null, {}, 1500, "", false)
	await process_frame
	var title: Label = menu.get_node("%Jacket/Title")
	_check(title.get_visible_line_count() == 2, "wrap long titles")
	_check(menu.get_node("%Hint").visible, "prompt to regrip a held note")
	snapshot.holding = false
	snapshot.automatic = true
	menu.present(snapshot, null, {}, 1500, "studio.interrupted", false)
	_check(menu.get_node("%Options").caption == "play.skin" and menu.get_node("%Hint").visible, "automation and interruption")
	scene.get_node("Offsets").round_chart({"match": true})
	_check(not menu.get_node("%Offset").visible, "Online matches hide offset control")
	print("Pause controls: ", _errors, " errors")
	quit(int(_errors != 0))
