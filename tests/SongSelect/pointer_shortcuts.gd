extends SceneTree
## Exercise actual button hit testing and drag ownership in the offline selection scene.

var _errors := 0
var _page: Control
var _launches := []

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, message: String) -> void:
	if not ok:
		push_error(message)
		_errors += 1

func _button(at: Vector2, button: MouseButton, down: bool, shift := false, device := 0) -> void:
	var event := InputEventMouseButton.new()
	event.position = at
	event.button_index = button
	event.pressed = down
	event.shift_pressed = shift
	event.device = device
	if down:
		event.button_mask = MOUSE_BUTTON_MASK_RIGHT if button == MOUSE_BUTTON_RIGHT else MOUSE_BUTTON_MASK_LEFT
	root.push_input(event, true)

func _move(at: Vector2, held: MouseButtonMask) -> void:
	var event := InputEventMouseMotion.new()
	event.position = at
	event.button_mask = held
	root.push_input(event, true)

func _click(control: Control, button := MOUSE_BUTTON_LEFT, shift := false) -> void:
	var point := control.get_global_rect().get_center()
	_button(point, button, true, shift)
	_button(point, button, false, shift)

func _ctrl(down: bool) -> void:
	var event := InputEventKey.new()
	event.keycode = KEY_CTRL
	event.physical_keycode = KEY_CTRL
	event.pressed = down
	event.ctrl_pressed = down
	Input.parse_input_event(event)
	Input.flush_buffered_events()

func _run() -> void:
	root.size = Vector2i(2560, 1440)
	var demo := preload("res://dev/song_select_preview.tscn").instantiate()
	root.add_child(demo)
	await process_frame
	_page = demo.get_node("Select")
	_page.configure({"gain": 0.0, "muted": true, "motion": false})
	_page.chosen.connect(func(index: int, data: Dictionary) -> void:
		_launches.append([index, data.get("autoplay", false)]))
	var header: Control = _page.bars.get_node("Header")
	for removed in ["Open", "Downloads", "Artwork"]:
		_check(not header.has_node(removed), "No extra header action: " + removed)
	_click(header.get_node("All"))
	_check(_page.popups.get_node("Sources/Downloads").is_visible_in_tree(), "Active ALL opens sources")
	_page.popups.close()
	_footer(demo.get_node("Mods"))
	_browse()
	await _artwork()
	_launch()
	print("Song selection pointer shortcuts: %d errors" % _errors)
	quit(_errors)

func _footer(mods: Control) -> void:
	var chart: int = _page._chart.index
	var footer: Control = _page.bars.get_node("Footer")
	var mod_button: BaseButton = footer.get_node("Mods")
	var player: Control = footer.get_node("Player")
	_check(not footer.has_node("Shuffle") and not player.has_node("Prev") and not player.has_node("Next")
		and player.get_node("Listen").get_script() == null, "No transport icons in the footer")
	var wave := player.get_node("Seek") as Control
	_check(not footer.has_node("Skins") and _page.bars.has_node("Header/Skins"), "One skin picker in the header")
	_check(wave.size.x <= 360 and wave.size.x > 0 and wave.global_position.x > footer.get_node("Judgement").get_global_rect().end.x,
			"Waveform stays compact and clear of judgement")
	_check(footer.size.y == _page.bars.get_node("Header").size.y, "Both selection bars have the same height")
	var clock := player.get_node("Listen") as Control
	var practice := player.get_node("Practice") as Control
	if footer.size.x >= 1920:
		var start := footer.get_node("Start") as Control
		_check(is_equal_approx(practice.get_global_rect().end.x + 10, start.global_position.x),
				"Preview controls sit beside the YOKKO button")
		_check(is_equal_approx(clock.get_global_rect().end.x, practice.global_position.x),
				"Practice sits directly beside the preview time")
	_check(wave.get_global_rect().end.x < clock.global_position.x and clock.get_global_rect().end.x <= practice.global_position.x,
			"Seek, playback and practice have separate hit areas")
	_page.rate_requested.emit(1.25)
	_check(mod_button.active, "The rate modifier is visible")
	_click(mod_button, MOUSE_BUTTON_RIGHT)
	_check(not mods.visible and mods.summary().keys.is_empty() and _page._rate == 1.0,
		"Right-click clears mods without opening the picker")
	_check(_page._chart.index == chart and _page.carousel.viewport_row == -1,
		"Footer clicks leave the list at the selected difficulty")

func _browse() -> void:
	var list: Control = _page.carousel
	var bounds := list.get_global_rect()
	var top := bounds.position + Vector2(12, 1)
	var bottom := top + Vector2(0, bounds.size.y - 2)
	var point: Vector2 = list._marked.get_global_rect().get_center()
	var chart: int = _page._chart.index
	_button(point, MOUSE_BUTTON_RIGHT, true)
	_move(bottom, MOUSE_BUTTON_MASK_RIGHT)
	_check(list.viewport_row == _page._count - 1, "Right drag reaches the last song")
	_move(top, MOUSE_BUTTON_MASK_RIGHT)
	_button(top, MOUSE_BUTTON_RIGHT, false)
	_check(list.viewport_row == 0 and _page._chart.index == chart and not _page.get_node("Tools").visible,
		"Scrubbing back to the first song keeps the original chart and suppresses the menu")
	_button(bottom, MOUSE_BUTTON_RIGHT, true)
	_check(list.viewport_row == _page._count - 1, "Right press in blank space immediately positions the list")
	list.notification(Node.NOTIFICATION_WM_WINDOW_FOCUS_OUT)
	_move(top, MOUSE_BUTTON_MASK_RIGHT)
	_button(top, MOUSE_BUTTON_RIGHT, false)
	_check(list.viewport_row == _page._count - 1, "A canceled drag cannot keep moving")
	_page._select(_page._position)
	point = list._marked.get_global_rect().get_center()
	_button(point, MOUSE_BUTTON_RIGHT, true)
	_button(point + Vector2(2, 2), MOUSE_BUTTON_RIGHT, false)
	_check(_page.get_node("Tools").visible and _page._chart.index == chart, "A small jitter still opens options")
	_page.get_node("Tools").close()
	_button(point, MOUSE_BUTTON_RIGHT, true)
	_page.popups.toggle("Display")
	_button(point, MOUSE_BUTTON_RIGHT, false)
	_check(not _page.get_node("Tools").visible and _page.popups.visible, "Opening a panel cancels a pending context click")
	_page.popups.close()
	_check(_launches.is_empty(), "Browsing cannot start a chart")

func _artwork() -> void:
	var blank := _page.get_global_rect().get_center()
	var art: Node = _page.artwork
	_button(blank, MOUSE_BUTTON_LEFT, true)
	await create_timer(0.24).timeout
	_check(art.viewing and not _page.carousel.is_processing_input(), "Holding the background reveals the art")
	_button(blank, MOUSE_BUTTON_LEFT, false)
	_check(not art.viewing and _page.carousel.is_processing_input(), "Release returns to the list")
	_button(blank, MOUSE_BUTTON_LEFT, true)
	_move(blank + Vector2(0, 25), MOUSE_BUTTON_MASK_LEFT)
	await create_timer(0.24).timeout
	_check(not art.viewing, "A drag is not a background hold")
	_button(blank, MOUSE_BUTTON_LEFT, false)
	_button(blank, MOUSE_BUTTON_LEFT, true, false, InputEvent.DEVICE_ID_EMULATION)
	_check(not art.is_processing_input(), "Emulated touch stays out of the desktop gesture")
	_button(blank, MOUSE_BUTTON_LEFT, false, false, InputEvent.DEVICE_ID_EMULATION)
	_button(blank, MOUSE_BUTTON_LEFT, true)
	await create_timer(0.24).timeout
	_page.notification(Node.NOTIFICATION_APPLICATION_FOCUS_OUT)
	_check(not art.viewing and _page.carousel.is_processing_input(), "Switching windows releases the preview")
	_button(blank, MOUSE_BUTTON_LEFT, false)
	_page.notification(Node.NOTIFICATION_APPLICATION_FOCUS_IN)
	_click(_page.bars.get_node("Header/Display"))
	_click(_page.popups.get_node("Display/Artwork"))
	_button(blank, MOUSE_BUTTON_LEFT, false)
	_check(art.viewing, "The artwork button opens the illustration and survives mouse release")
	_click(_page)
	_check(not art.viewing, "Clicking the illustration returns to selection")

func _launch() -> void:
	var chart: int = _page._chart.index
	_ctrl(true)
	_click(_page.bars.get_node("Footer/Start"))
	_click(_page.carousel._marked)
	_ctrl(false)
	_click(_page.carousel._marked)
	_check(_launches == [[chart, true], [chart, true], [chart, false]],
		"Ctrl-click starts one autoplay round from PLAY or the selected difficulty")
