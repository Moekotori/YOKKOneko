extends SceneTree
## Run only with isolated APPDATA. Optional --capture takes a full desktop preview.
var _page: Control
var _end := 0
var _failed := false

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, message: String) -> void:
	if not ok:
		_failed = true
		push_error(message)

func _key(key: Key, alt := false, shift := false) -> void:
	for pressed in [true, false]:
		var event := InputEventKey.new()
		event.keycode = key
		event.physical_keycode = key
		event.pressed = pressed
		event.alt_pressed = alt
		event.shift_pressed = shift
		root.push_input(event, true)

func _click(button: Control, double := false) -> void:
	for pressed in [true, false]:
		var event := InputEventMouseButton.new()
		event.position = button.get_global_rect().get_center()
		event.button_index = MOUSE_BUTTON_LEFT
		event.pressed = pressed
		event.double_click = double and pressed
		root.push_input(event, true)

func _signal_at(audio: Node, preview: Node, seconds: float) -> bool:
	if preview.Busy() or preview.Position() < seconds or preview.Position() >= seconds + 1.0:
		return false
	var bands: PackedByteArray = audio.ReadSpectrum()
	return not bands.is_empty() and Array(bands).max() > 40

func _wait(ready: Callable, reason: String) -> bool:
	while not ready.call() and Time.get_ticks_msec() < _end and _page._state != "error":
		await process_frame
	if ready.call():
		return true
	push_error("Timeout: %s, state %s - %s / %s" % [reason, _page._state, _page.get_node("Overlay/Card/Details").text,
		_page.get_node("Dan/Frame/Status").text])
	quit(1)
	return false

func _run() -> void:
	if not OS.has_environment("NEKO_ISOLATED_DAN") or OS.get_environment("NEKO_ISOLATED_DAN") != OS.get_environment("APPDATA"):
		push_error("Use a temporary APPDATA with NEKO_ISOLATED_DAN set to the same path")
		quit(1)
		return
	TranslationServer.set_locale("zh_CN")
	root.mode = Window.MODE_WINDOWED
	root.size = Vector2i(2560, 1440)
	var audio := load("res://app/WindowsAudio.cs").new() as Node
	root.add_child(audio)
	audio.SetGain(0.0)
	_page = load("res://pages/play/play.tscn").instantiate()
	root.add_child(_page)
	var folder := preload("courses.gd").make()
	_page.open(audio, {"mode": 0, "id": "", "hz": 48000, "frames": 0}, {}, folder)
	var picker := _page.get_node("Select")
	var model := _page.get_node("Round")
	var preview := _page.get_node("Preview")
	var mods := _page.get_node("Mods/Model")
	var browser := _page.get_node("Dan")
	var list := browser.get_node("Frame/Courses")
	var header := browser.get_node("Frame/Header")
	var detail := browser.get_node("Frame/Detail")
	var songs := detail.get_node("Tracks/Scroll/List")
	_end = Time.get_ticks_msec() + (11000 if "--capture" in OS.get_cmdline_user_args() else 8000)
	if not await _wait(func(): return not picker._busy() and picker._chart.has("index"), "open library"):
		return
	var index: int = picker._chart.index
	mods.ToggleMod("autoplay")
	var previous: String = mods.SerializePreferences()
	_key(KEY_D, true)
	if not await _wait(func(): return detail.is_visible_in_tree(), "inspect course"):
		return
	_check(not picker.visible and list._count == 13, "Only 13 real 4K/7K courses, got %d" % list._count)
	_check(list.get_node("Rows").get_child_count() == 9, "Seven rows plus two scrolling buffers")
	header.get_node("Keys/Seven").pressed.emit()
	_check(list._count == 2, "7K key restriction")
	list.get_node("Search").text = "冬日"
	list.get_node("Search").text_changed.emit("冬日")
	if not await _wait(func(): return detail.visible, "inspect local course"):
		return
	_check(list._count == 1 and detail.get_node("Target").text.begins_with("93"), "Search unknown course by song title")
	_check(detail.get_node("Mods")._codes == PackedStringArray(["MR"]), "Restrict unknown course mods")
	list.get_node("Search").text = "Just a Song"
	list.get_node("Search").text_changed.emit("Just a Song")
	_check(not detail.visible and list._count == 0, "No ordinary fallback")
	list.get_node("Search").text = ""
	header.get_node("Keys/All").pressed.emit()
	_key(KEY_PAGEDOWN)
	_check(list._row == 7, "Next page")
	list.get_node("Search").text = "Malody"
	list.get_node("Search").text_changed.emit("Malody")
	var halo: Button = detail.get_node("Halo")
	_check(halo.visible and detail.get_node("Judge").text == "Malody PC B", "Regular PC judge")
	halo.button_pressed = true
	_check(detail.get_node("Judge").text == "Malody PC C" and detail.get_node("Target").text == "95%", "Strict variant")
	list.get_node("Search").text = ""
	list.get_node("Search").text_changed.emit("")
	for i in 3:
		_key(KEY_DOWN)
	if not await _wait(func(): return detail.visible, "inspect REFORM"):
		return
	_check(detail.get_node("Tracks")._count == 4, "All four songs")
	var full := detail.get_node("Tracks/Full")
	_check(full.visible and full._selected and full.get_node("Title").text == "完整段位", "Default full course")
	_check(not detail.get_node("Practice").visible and detail.get_node("Start").caption == "dan.play", "One play button")
	if not await _wait(func(): return songs.get_child(3)._rating.unit == "star", "marathon ratings"):
		return
	var normal: float = songs.get_child(0)._rating.level
	_check(normal > 0 and songs.get_child(1)._rating.level != normal, "Rate each song separately")
	var cards := list.get_node("Rows").get_children()
	var rounded := preload("res://themes/fonts/round_display.tres")
	_check(detail.get_node("Name").get_theme_font("font") == rounded and
		cards[3].get_node("Title").get_theme_font("font") == rounded, "Use settings font for both course names")
	_check(not detail.has_node("Crest") and detail.get_node("Edition").text.begins_with("4K"),
		"Show keys in the edition line without a crest")
	if not await _wait(func(): return cards.all(func(c): return c._rating.unit == "star"), "course ratings"):
		return
	var whole: float = cards[3]._rating.level
	var intro: float = cards[0]._rating.level
	_check(whole > normal and intro > 0 and intro < whole, "Full chart rating on selected and other ranks")
	for card in cards:
		_check(card.get_node("Rating").get_rect().end.x < card.get_node("Artist").position.x, "Space for course stars")
	var strip := detail.get_node("Mods")
	var speed: Button = strip._speed
	_check(strip.get_node("Buttons").get_child_count() == strip._codes.size() - 1 and
		speed.text == "DT" and not speed.button_pressed, "DT and NC share one inactive button")
	_click(speed)
	_check(speed.button_pressed and speed.text == "DT" and strip.get_node("Rate").caption == "1.5×", "Enable DT")
	if not await _wait(func(): return songs.get_child(0)._rating.level > normal and cards[3]._rating.level > whole, "DT ratings"):
		return
	_check(cards[0]._rating.level == intro, "Course mods only affect the selected rank")
	var fast: float = cards[3]._rating.level
	_click(speed)
	_check(speed.button_pressed and speed.text == "NC" and strip.get_node("Rate").caption == "1.5×", "DT to NC")
	if not await _wait(func(): return cards[3]._rating.level == fast and songs.get_child(0)._rating.level > normal, "NC ratings"):
		return
	if not await _wait(func(): return browser.get_node("Audition")._span.y > 0 and _signal_at(audio, preview, 2.0), "NC preview"):
		return
	_click(speed)
	_check(not speed.button_pressed and speed.text == "DT" and strip.get_node("Rate").caption == "1.0×", "NC to off")
	if not await _wait(func(): return songs.get_child(0)._rating.level == normal and cards[3]._rating.level == whole, "normal ratings"):
		return
	_check(detail.get_node("Target").text.begins_with("96"), "REFORM target")
	_check(not detail.has_node("Rule") and not detail.get_node("Master").visible, "No pause badge")
	if not await _wait(func(): return _signal_at(audio, preview, 2.0), "decoded first song preview"):
		return
	_check("AD" not in browser.get_node("Bridge").ToggleAllowed("AD").active, "Reject forbidden request")
	if "--capture" in OS.get_cmdline_user_args() and DisplayServer.get_name() != "headless":
		await create_timer(0.5).timeout
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png("user://courses.png")
	_key(KEY_RIGHT)
	_check(detail.get_node("Tracks").selected == 0 and not full._selected, "Choose first song")
	_key(KEY_RIGHT)
	_check(detail.get_node("Tracks").selected == 1, "Select second song")
	if not await _wait(func(): return _signal_at(audio, preview, 15.0), "preview second song in same file"):
		return
	preview.Seek(28.1 / preview.Duration())
	if not await _wait(func(): return _signal_at(audio, preview, 15.0), "loop the selected song"):
		return
	_key(KEY_ENTER)
	if not await _wait(func(): return _page._state == "playing", "Enter on second song"):
		return
	_check(not model.Position().has("dan") and model.Position().from == 13000 and model.Position().to < 32000,
		"Enter plays only the selected song")
	model.Leave()
	if not await _wait(func(): return not browser.returning and detail.is_visible_in_tree(), "return to second song"):
		return
	_click(full)
	_check(full._selected and not browser.returning, "Select full course without starting")
	_key(KEY_ENTER)
	if not await _wait(func(): return _page._state == "playing", "launch"):
		return
	var run: Dictionary = model.Position()
	_check(preview.Duration() == 0 and not preview.Busy(), "Release preview before challenge")
	_check(not run.automatic and run.get("dan", {}).get("target", 0) == 96, "Scored rules override autoplay")
	_check(_page.get_node("RoundControls/DanHud").visible, "Course HUD")
	model.PauseRound()
	if not await _wait(func(): return _page._state == "paused", "pause"):
		return
	_check(model.Position().dan.invalid, "Forbidden pause voids qualification")
	_page._retry()
	if not await _wait(func(): return _page._state == "playing", "retry"):
		return
	_check(not model.Position().dan.invalid, "Fresh attempt on retry")
	model.Leave()
	if not await _wait(func(): return not browser.returning and detail.is_visible_in_tree(), "return to browser"):
		return
	_check(list._row == 3 and not picker.visible, "Return to selected rank")
	if not await _wait(func(): return _signal_at(audio, preview, 2.0), "preview on return"):
		return
	_click(songs.get_child(1))
	_check(not browser.returning and detail.get_node("Tracks").selected == 1, "Click only selects the song")
	_click(songs.get_child(1), true)
	_check(browser.returning and browser.visible and songs.get_child(1).scale.x < 1.0,
		"Double click gives feedback before fading")
	_click(songs.get_child(2))
	if "--capture" in OS.get_cmdline_user_args() and DisplayServer.get_name() != "headless":
		await create_timer(0.065).timeout
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png("user://practice-transition.png")
	if not await _wait(func(): return _page._state == "playing", "practice"):
		return
	run = model.Position()
	_check(not run.has("dan") and run.from == 13000 and run.to < 32000 and run.countdown_ms == 0,
		"Practice only the second song with a normal two-second approach")
	if not await _wait(func(): return not browser.visible, "finish fading over the round"):
		return
	model.Leave()
	if not await _wait(func(): return not browser.returning and detail.is_visible_in_tree(), "leave practice"):
		return
	_check(detail.get_node("Tracks").selected == 1 and songs.get_child(1).scale == Vector2.ONE and browser.scale == Vector2.ONE,
		"Remember practiced song and restore the row")
	if not await _wait(func(): return _signal_at(audio, preview, 15.0), "preview practiced song"):
		return
	_click(detail.get_node("Start"))
	_check(songs.get_child(1).scale.x < 1.0, "Footer practice confirms the selected song")
	if not await _wait(func(): return _page._state == "playing", "footer practice"):
		return
	_check(model.Position().from == 13000 and model.Position().countdown_ms == 0, "Footer uses the same opening")
	model.Leave()
	if not await _wait(func(): return not browser.returning and detail.is_visible_in_tree(), "quick return during fade"):
		return
	list.get_node("Search").text = "Just a Song"
	list.get_node("Search").text_changed.emit("Just a Song")
	if not await _wait(func(): return not preview.Busy() and not audio.Running(), "stop when no courses match"):
		return
	list.get_node("Search").text = "Celestial"
	list.get_node("Search").text_changed.emit("Celestial")
	_check(list._count == 1 and detail.get_node("Tracks")._count == 2, "Independent songs")
	if not await _wait(func(): return songs.get_child(1)._rating.unit == "star", "independent ratings"):
		return
	_check(songs.get_child(1)._rating.level > 0 and songs.get_child(1)._rating.level < normal,
		"Recycled row shows the short independent chart's stars")
	if not await _wait(func(): return cards[0]._rating.unit == "star", "independent course rating"):
		return
	_check(cards[0].get_node("Artist").text.begins_with("AVG") and cards[0]._rating.level ==
		(songs.get_child(0)._rating.level + songs.get_child(1)._rating.level) / 2, "Label independent course average")
	await process_frame
	_click(songs.get_child(1))
	_check(not browser.returning and detail.get_node("Tracks").selected == 1, "Select independent song")
	_click(songs.get_child(1), true)
	if not await _wait(func(): return _page._state == "playing", "independent practice"):
		return
	run = model.Position()
	_check(not run.has("dan") and run.from == 0 and run.to == 1450 and run.countdown_ms == 0,
		"Independent practice without credit or countdown")
	model.Leave()
	if not await _wait(func(): return not browser.returning and detail.is_visible_in_tree(), "leave independent practice"):
		return
	await process_frame
	_click(strip._speed)
	_click(strip._speed)
	_click(songs.get_child(0).get_node("Challenge"))
	if not await _wait(func(): return _page._state == "results", "short manual result"):
		return
	var report := _page.get_node("Overlay/DanReport")
	_check(report.is_visible_in_tree() and report._songs.size() == 1 and report._songs[0].miss > 0,
		"Ordinary result board includes per-song breakdown")
	_check(not model.Results().dan.passed, "Missed song cannot clear")
	_check(model.Results().rate == 1.5 and model.Results().fingerprint == "nightcore", "Launch with NC alone")
	model.Leave()
	if not await _wait(func(): return detail.is_visible_in_tree(), "leave results"):
		return
	_check(strip._speed.button_pressed and strip._speed.text == "NC", "Restore NC after challenge")
	_key(KEY_ESCAPE)
	if not await _wait(func(): return picker.visible and not picker._busy() and preview.Duration() > 0, "restore picker and music"):
		return
	_check(picker._chart.index == index and mods.SerializePreferences() == previous, "Maintain regular settings")
	picker._set_motion(false, false)
	_key(KEY_D, true)
	if not await _wait(func(): return detail.is_visible_in_tree(), "reopen with cached courses"):
		return
	_check(list._count == 13 and list.get_node("Search").text.is_empty(), "Clean filters when reopening")
	_key(KEY_RIGHT)
	_key(KEY_ENTER, false, true)
	_check(not browser.visible and browser.returning, "Shift+Enter skips the transition with motion off")
	if not await _wait(func(): return _page._state == "playing", "keyboard practice"):
		return
	_check(model.Position().from == 0 and model.Position().countdown_ms == 0, "Keyboard practice uses normal intro")
	model.Leave()
	if not await _wait(func(): return not browser.returning and detail.is_visible_in_tree(), "leave keyboard practice"):
		return
	_key(KEY_ESCAPE)
	print("Dan browser: ", "failed" if _failed else "passed")
	quit(1 if _failed else 0)
