extends SceneTree
## Drive the real toolbar and shared settings with the offline selection fixture.
var _errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, what: String) -> void:
	if not ok:
		_errors += 1
		push_error(what)

func _mouse(control: Control, button: MouseButton, pressed: bool, fraction := 0.5) -> void:
	var event := InputEventMouseButton.new()
	event.button_index = button
	event.pressed = pressed
	event.position = control.get_global_transform_with_canvas() * (control.size * Vector2(fraction, 0.5))
	root.push_input(event, true)

func _click(control: Control, fraction := 0.5, button := MOUSE_BUTTON_LEFT) -> void:
	_mouse(control, button, true, fraction)
	_mouse(control, button, false, fraction)

func _key(code: Key, alt := false, ctrl := false) -> void:
	for down in [true, false]:
		var event := InputEventKey.new()
		event.keycode = code
		event.physical_keycode = code
		event.pressed = down
		event.alt_pressed = alt
		event.ctrl_pressed = ctrl
		root.push_input(event)

func _choose_output(quick: Control, mode: int, index: int, id: String) -> void:
	var previous: Dictionary = quick._settings.duplicate()
	_click(quick.device)
	await process_frame
	if quick.list.mode.selected != mode:
		_click(quick.list.mode.get_node("Tabs").get_child(mode))
		await process_frame
	_check(quick._settings == previous, "Browsing must not switch outputs")
	_click(quick.list.rows.get_child(index))
	await process_frame
	_check(quick._settings.mode == mode and quick._settings.id == id and not quick.list.visible,
		"Apply output %d %s" % [mode, id])

func _run() -> void:
	root.size = Vector2i(2560, 1440)
	TranslationServer.set_locale("zh_CN")
	var fixture := preload("res://dev/song_select_preview.tscn").instantiate()
	root.add_child(fixture)
	var page := fixture.get_node("Select")
	var drawer: Control = fixture.get_node("Options").drawer
	var tuning: RefCounted = drawer.tuning
	var speaker: BaseButton = page.bars.get_node("Header/Volume")
	var mixer: Control = page.popups.mixer
	var master: HSlider = mixer.get_node("Master/Slider")
	var music: HSlider = mixer.get_node("Music/Slider")
	var hits: HSlider = mixer.get_node("Hits/Slider")
	page.configure({"motion": false, "gain": 0.55, "muted": false})
	tuning.write({"music": 72, "hits": 36}, "")
	await process_frame
	await process_frame
	_click(speaker)
	await process_frame
	await process_frame
	_check(mixer.is_visible_in_tree() and master.value == 55 and music.value == 72 and hits.value == 36,
		"Speaker opens the saved mix")
	if DisplayServer.get_name() != "headless":
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png("user://song-mixer.png")
	if OS.has_feature("windows"):
		var quick: Control = page.popups.quick_output
		var picker: Button = quick.device
		var panel: Control = page.popups.get_node("Sound")
		_check(panel.size.x <= 352 and panel.size.y <= 180 and panel.get_global_rect().encloses(quick.get_global_rect()),
			"Compact mixer includes output controls")
		_check(picker.text.contains(TranslationServer.translate("audio.default")) and
			picker.tooltip_text.contains("Speakers"), "Follow default in shared mode")
		quick._devices = quick._devices.duplicate()
		for i in 8:
			quick._devices.append({"mode": 0, "id": str(i), "name": "Monitor %d (High Definition Audio Device)" % i})
		_click(picker)
		await process_frame
		await process_frame
		var full_height: float = quick.list.size.y
		_check(quick.list.get_global_rect().encloses(quick.list.mode.get_global_rect()), "All output tabs fit in the list")
		_check(quick.list.visible and panel.size.x <= 352 and panel.size.y <= 405 and
			quick.list.scroll.get_v_scroll_bar().visible, "Bound long lists within the mixer")
		if DisplayServer.get_name() != "headless":
			await RenderingServer.frame_post_draw
			root.get_texture().get_image().save_png("user://song-outputs.png")
		_click(quick.list.scroll, 0.5, MOUSE_BUTTON_WHEEL_DOWN)
		await process_frame
		_check(quick.list.scroll.scroll_vertical > 0, "Scroll inside the device list")
		_key(KEY_ESCAPE)
		await process_frame
		_check(not quick.list.visible and mixer.is_visible_in_tree(), "Close only the device list")
		var motion := preload("res://components/motion/preference.gd").of(quick)
		motion.configure(null, true)
		_click(picker)
		await process_frame
		await process_frame
		var partial: float = quick.list.custom_minimum_size.y
		_check(partial > 0 and partial < full_height and quick.list.modulate.a < 1, "Reveal devices gradually")
		_click(picker)
		await process_frame
		_check(quick.list.visible and quick.list.custom_minimum_size.y < partial, "Reverse while opening")
		_click(picker)
		motion.configure(null, false)
		await process_frame
		_check(quick.list.size.y == full_height and quick.list.modulate.a == 1, "Disabling motion settles an interrupted reveal")
		motion.configure(null, true)
		_key(KEY_ESCAPE)
		await create_timer(0.19).timeout
		_check(not quick.list.visible and panel.size.y <= 180, "Collapse back to the compact mixer")
		motion.configure(null, false)
		await _choose_output(quick, 0, 2, "usb")
		await _choose_output(quick, 1, 2, "usb")
		_check(picker.text.contains("Exclusive"), "Exclusive on the same DAC")
		_key(KEY_ESCAPE)
		_click(speaker)
		await process_frame
		_check(picker.text.contains("Exclusive") and picker.text.contains("USB DAC"), "Reopen with applied settings")
		await _choose_output(quick, 2, 0, "asio")
		_check(picker.text.contains("ASIO") and quick._settings.hz == 48000, "ASIO needs a fixed sample rate")
		await _choose_output(quick, 1, 0, "")
		await _choose_output(quick, 0, 0, "")
	var chart: int = page._chart.index
	_mouse(hits, MOUSE_BUTTON_LEFT, true)
	_check(mixer.get_node("Hits/Value").text == "50%" and tuning.value("hits") == 36,
		"Readout updates before committing a drag")
	_mouse(hits, MOUSE_BUTTON_LEFT, false)
	_check(tuning.value("hits") == 50 and tuning.value("music") == 72, "Hit sounds commit independently")
	_click(hits, 0.5, MOUSE_BUTTON_WHEEL_DOWN)
	_check(tuning.value("hits") == 49 and page._chart.index == chart and mixer.is_visible_in_tree(),
		"Wheel changes one point without switching songs or dismissing the panel")
	_click(mixer.get_node("Hits/Mute"))
	_check(tuning.value("hits") == 0 and not page.popups.volume.muted, "Mute only hit sounds")
	_click(mixer.get_node("Music/Mute"))
	_click(mixer.get_node("Hits/Mute"))
	_check(tuning.value("hits") == 49 and tuning.value("music") == 0, "Recall each channel independently")
	_click(mixer.get_node("Music/Reset"))
	_check(tuning.value("music") == 100 and tuning.value("hits") == 49, "Channel reset")
	_key(KEY_UP, true)
	_key(KEY_M, true)
	_check(master.value == 60 and speaker.glyph == "mute" and mixer.get_node("Master/Mute").active,
		"Master shortcuts synchronize both speakers")
	_click(mixer.get_node("Master/Mute"))
	_check(master.value == 60 and speaker.glyph == "volume", "Master unmute keeps the previous gain")
	_click(mixer.get_node("Master/Reset"))
	_check(master.value == 55 and tuning.value("hits") == 49, "Master reset preserves the mix")
	_key(KEY_O, false, true)
	await process_frame
	_check(not mixer.is_visible_in_tree() and drawer.visible and drawer.get_node("%PlayHits/Slider").value == 49,
		"Settings opens with the current mix")
	drawer.get_node("%PlayMusic/Slider").value = 63
	drawer.close()
	await process_frame
	# Closing the drawer restores its motion preference. Compare settled layout bounds.
	page.popups.motion = false
	_click(speaker)
	await process_frame
	_check(mixer.is_visible_in_tree() and music.value == 63 and hits.value == 49,
		"Reopening reads edits from the drawer")
	for locale in ["ko", "ja", "en", "zh_CN"]:
		TranslationServer.set_locale(locale)
		await process_frame
		await process_frame
		_check(master.global_position.x == hits.global_position.x and hits.global_position.x == music.global_position.x
			and hits.size.x >= 110 and mixer.get_global_rect().encloses(mixer.get_node("Hits/Reset").get_global_rect()),
			"Aligned controls in %s, slider width %.1f" % [locale, hits.size.x])
	_mouse(music, MOUSE_BUTTON_LEFT, true)
	_key(KEY_ESCAPE)
	_mouse(music, MOUSE_BUTTON_LEFT, false)
	_check(not page.popups.visible and tuning.value("music") == 50, "Closing during a drag commits the last level")
	print("Song mixer: ", _errors, " errors")
	quit(int(_errors != 0))
