extends SceneTree
## Run against the in-memory picker. Optional --capture writes only preview images.

var errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, label: String) -> void:
	if not ok:
		push_error(label)
		errors += 1

func _key(code: Key, shift := false) -> void:
	var event := InputEventKey.new()
	event.keycode = code
	event.physical_keycode = code
	event.shift_pressed = shift
	event.pressed = true
	root.push_input(event, true)
	event.pressed = false
	root.push_input(event, true)

func _mouse(at: Vector2, down: bool, button := MOUSE_BUTTON_LEFT) -> void:
	var event := InputEventMouseButton.new()
	event.position = at
	event.button_index = button
	event.pressed = down
	root.push_input(event, true)

func _click(node: Control) -> void:
	var at := node.get_global_rect().get_center()
	_mouse(at, true)
	_mouse(at, false)

func _type(entry: LineEdit, text: String) -> void:
	entry.grab_focus()
	entry.select_all()
	for character in text:
		var event := InputEventKey.new()
		event.keycode = character.unicode_at(0)
		event.unicode = event.keycode
		event.pressed = true
		root.push_input(event, true)
		event.pressed = false
		root.push_input(event, true)

func _capture(label: String) -> void:
	if DisplayServer.get_name() == "headless" or "--capture" not in OS.get_cmdline_user_args():
		return
	await process_frame
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png("user://offset-" + label + ".png")

func _run() -> void:
	root.mode = Window.MODE_WINDOWED
	root.size = Vector2i(2560, 1440)
	TranslationServer.set_locale("zh_CN")
	var fixture := preload("res://dev/song_select_preview.tscn").instantiate()
	root.add_child(fixture)
	var select := fixture.get_node("Select")
	var panel := fixture.get_node("OffsetPanel")
	var editor := panel.get_node("%Editor")
	var entry: LineEdit = editor.entry
	var ruler: HSlider = editor.ruler
	var badge: BaseButton = select.bars.get_node("Header/Offset")
	select.configure({"gain": 0.0, "muted": true, "motion": false})
	await process_frame
	await process_frame
	var identity: String = select.offset_chart().identity
	var settings = fixture.get_node("Offsets")._settings
	_check(badge.visible and not badge.active and badge.caption == "0 ms", "Offset button at defaults")
	select.bars.query.grab_focus()
	_key(KEY_F7)
	_check(not panel.visible, "Typing must not open the editor")
	select.bars.query.release_focus()
	_key(KEY_F7)
	await process_frame
	_check(panel.visible and not select.can_process() and panel._key == "song", "F7 opens current difficulty")
	var zoom: Button = editor.get_node("Zoom")
	_check(not entry.get_global_rect().intersects(zoom.get_global_rect()), "Input and scale switch have separate hit areas")
	_check(not ruler.get_global_rect().intersects(zoom.get_global_rect()), "Zoom stays clear of the draggable scale")
	await _capture("default")
	_key(KEY_RIGHT)
	_key(KEY_RIGHT, true)
	_mouse(ruler.get_global_rect().get_center(), true, MOUSE_BUTTON_WHEEL_UP)
	_check(entry.text == "+12" and settings.value("song", identity) == 0, "1/10 ms steps and wheel stay in the draft")
	_click(editor.get_node("Less"))
	_click(editor.get_node("Later"))
	_check(entry.text == "+21", "Step buttons")
	_click(panel.get_node("%Reset"))
	_check(entry.text == "0", "Reset current field")
	var at := ruler.get_global_rect().get_center()
	_mouse(at, true)
	var motion := InputEventMouseMotion.new()
	motion.position = at + Vector2((ruler.size.x - ruler.get_theme_icon("grabber").get_width()) / 4, 0)
	motion.relative = motion.position - at
	motion.button_mask = MOUSE_BUTTON_MASK_LEFT
	root.push_input(motion, true)
	_mouse(motion.position, false)
	_check(entry.text == "+50", "Drag on fine scale")
	_click(zoom)
	_check(ruler.max_value == 1000 and ruler.value == 50, "Zoom preserves value")
	_click(zoom)
	_check(ruler.min_value == -100 and ruler.max_value == 100 and ruler.value == 50, "Zoom back to fine scale")
	_type(entry, "-1001")
	_key(KEY_ENTER)
	_check(panel.visible and panel.get_node("%Apply").disabled, "Reject out-of-bounds entry")
	var global_slider: HSlider = panel.get_node("%Global").ruler
	_mouse(global_slider.get_global_rect().get_center(), true, MOUSE_BUTTON_WHEEL_UP)
	_check(panel._key == "song" and global_slider.value == 0 and entry.text == "-1001", "Invalid input blocks other rows")
	_type(entry, "-18")
	var target := global_slider.get_global_rect().get_center() + Vector2((global_slider.size.x - global_slider.get_theme_icon("grabber").get_width()) / 4, 0)
	_mouse(target, true)
	_mouse(target, false)
	_check(panel._key == "global" and global_slider.value == 50 and entry.text == "-18", "Pointer directly sets another row")
	_mouse(ruler.get_global_rect().get_center(), true, MOUSE_BUTTON_WHEEL_DOWN)
	_check(panel._key == "song" and entry.text == "-19" and global_slider.value == 50, "Wheel targets the hovered row")
	_key(KEY_RIGHT)
	_click(panel.get_node("%Global").get_node("Select"))
	_type(editor.entry, "7")
	_click(panel.get_node("%Visual").get_node("Select"))
	_type(editor.entry, "25")
	_check(panel.get_node("%Total").text == "-11 ms", "Visual delay excluded from judgement")
	_click(panel.get_node("%Song").get_node("Select"))
	_check(entry.text == "-18", "Retain draft across rows")
	await _capture("panel")
	_click(panel.get_node("%Apply"))
	_check(not panel.visible and select.can_process() and settings.value("song", identity) == -18 and
		settings.value("global") == 7 and settings.value("visual") == 25 and badge.caption == "-11 ms", "Save and refresh header")
	await _capture("select")
	_key(KEY_DOWN)
	_check(select.offset_chart().identity != identity and badge.caption.contains("+7"), "Independent difficulty, shared global")
	_click(badge)
	_type(entry, "23")
	_key(KEY_ESCAPE)
	_check(not panel.visible and badge.caption.contains("+7"), "Esc discards changes")
	_key(KEY_UP)
	select._chart.stable_ms = -9
	_click(badge)
	await process_frame
	_click(panel.get_node("%Stable"))
	_check(panel.get_node("%Total").text == "-20 ms", "Optional stable correction")
	_click(panel.get_node("%Cancel"))
	_check(settings.value("stable") == 0, "Cancel stable change")
	TranslationServer.set_locale("en")
	root.size = Vector2i(1280, 720)
	await process_frame
	_key(KEY_F7)
	await process_frame
	_type(entry, "+1000")
	_key(KEY_PAGEUP)
	_key(KEY_PAGEDOWN)
	_check(ruler.value == 1000 and editor.get_node("More").disabled, "Navigate rows at upper limit")
	await _capture("en")
	_click(panel.get_node("%Undo"))
	_check(entry.text == "-18", "Revert difficulty")
	_type(entry, "-4")
	_key(KEY_ENTER)
	_check(not panel.visible and settings.value("song", identity) == -4, "Enter applies typed value")
	select.popups.group_changed.emit(3)
	_key(KEY_F7)
	_check(panel.visible and panel._key == "global" and not panel.get_node("%Song").visible, "Collection list has no difficulty target")
	_key(KEY_ESCAPE)
	fixture.queue_free()
	await process_frame
	print("Offset picker: ", errors, " errors")
	quit(int(errors != 0))
