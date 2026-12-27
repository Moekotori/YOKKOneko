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
	_click(speaker)
	await process_frame
	_check(mixer.is_visible_in_tree() and music.value == 63 and hits.value == 49,
		"Reopening reads edits from the drawer")
	for locale in ["ko", "ja", "en", "zh_CN"]:
		TranslationServer.set_locale(locale)
		await process_frame
		await process_frame
		_check(master.global_position.x == hits.global_position.x and hits.global_position.x == music.global_position.x
			and hits.size.x >= 190 and mixer.get_global_rect().encloses(mixer.get_node("Hits/Reset").get_global_rect()),
			"Aligned controls in %s, slider width %.1f" % [locale, hits.size.x])
	_mouse(music, MOUSE_BUTTON_LEFT, true)
	_key(KEY_ESCAPE)
	_mouse(music, MOUSE_BUTTON_LEFT, false)
	_check(not page.popups.visible and tuning.value("music") == 50, "Closing during a drag commits the last level")
	print("Song mixer: ", _errors, " errors")
	quit(int(_errors != 0))
