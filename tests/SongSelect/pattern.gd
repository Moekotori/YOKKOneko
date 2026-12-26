extends SceneTree
## Windows selection with bundled charts, silent shared output and an isolated user folder.

var _errors := 0
var _deadline: int

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, reason: String) -> void:
	if not ok:
		_errors += 1
		push_error(reason)

func _loaded(button: BaseButton) -> bool:
	while not button.is_visible_in_tree() and Time.get_ticks_msec() < _deadline:
		await process_frame
	_check(button.is_visible_in_tree(), "Missing pattern estimate")
	if not button.is_visible_in_tree():
		return false
	_check(button._profile.skills.size() == 7 and button._profile.msd > 0, "Expected Windows MinaCalc")
	_check(not button.button_pressed and not button.get_node("Breakdown").visible, "Collapsed at selection")
	_check(button.get_node("Summary/Primary").text == button._profile.primary, "Untranslated primary skill")
	print("Pattern %s, MSD %.2f, LN %.1f%%" % [button._profile.primary, button._profile.msd, button._profile.ln * 100])
	return true

func _click(button: BaseButton) -> void:
	for down in [true, false]:
		var click := InputEventMouseButton.new()
		click.button_index = MOUSE_BUTTON_LEFT
		click.position = button.get_global_rect().get_center()
		click.pressed = down
		root.push_input(click, true)

func _capture(file: String) -> void:
	if DisplayServer.get_name() != "headless":
		var hover := InputEventMouseMotion.new()
		hover.position = root.get_visible_rect().size * 0.5
		root.push_input(hover, true)
		await create_timer(.34).timeout
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png("user://" + file)

func _run() -> void:
	var path := OS.get_environment("NEKO_ISOLATED_PATTERN").replace("\\", "/").simplify_path()
	if path.is_empty() or not ProjectSettings.globalize_path("user://").simplify_path().begins_with(path + "/"):
		push_error("Use a temporary APPDATA and set NEKO_ISOLATED_PATTERN to the same directory")
		quit(1)
		return
	root.mode = Window.MODE_WINDOWED
	root.size = Vector2i(2560, 1440)
	TranslationServer.set_locale("zh_CN")
	_deadline = Time.get_ticks_msec() + 5500
	var audio := preload("res://app/WindowsAudio.cs").new()
	root.add_child(audio)
	audio.SetGain(0.0)
	var play: Control = load("res://pages/play/play.tscn").instantiate()
	root.add_child(play)
	play.open(audio, {"mode": 0, "id": "", "hz": 0, "frames": 0}, {}, "@builtin")
	var page := play.get_node("Select")
	var button := page.get_node("Surface/Details/Info/Pattern")
	var scores := page.get_node("Surface/Details/Scores")
	if await _loaded(button):
		_check(button._profile.skills.keys() == ["Stream", "Jumpstream", "Handstream", "Stamina",
			"JackSpeed", "Chordjack", "Technical"], "Original 4K skillset names")
		_check(scores.visible, "Personal scores visible by default")
		var first: float = button._profile.msd
		var old: int = page._chart.index
		page.rate_requested.emit(1.5)
		_check(not button.visible, "Clear the old rate while recalculating")
		if await _loaded(button):
			_check(button._profile.msd > first, "MSD follows rate changes")
			_click(button)
			await process_frame
			_check(button.get_node("Breakdown").is_visible_in_tree(), "Open 4K breakdown after rate change")
			await _capture("pattern-4k.png")
		page._move(1)
		_check(not button.visible and page._chart.index != old, "Clear the previous difficulty")
		page.bars.player._skills(old, {"primary": "JackSpeed"})
		_check(not button.visible, "Late result rejected")
		if await _loaded(button):
			_check(button._profile.keys == 7 and button._profile.skills.has("Chordstream")
				and button._profile.skills.has("Bracketing"), "Original 7K names")
			await _capture("pattern-folded.png")
			_click(button)
			await process_frame
			_check(button.get_node("Breakdown").is_visible_in_tree() and not scores.visible, "Open breakdown")
			await _capture("pattern.png")
			TranslationServer.set_locale("en")
			await process_frame
			_check(button.get_node("Summary/Primary").text == "Stream" and
				button.get_node("Summary/Secondary").text == "Chordstream", "Stable English labels")
			var escape := InputEventKey.new()
			escape.keycode = KEY_ESCAPE
			escape.pressed = true
			root.push_input(escape, true)
			escape.pressed = false
			root.push_input(escape, true)
			_check(scores.visible and not button.button_pressed, "Back restores personal scores")
			_click(button)
			_check(button.button_pressed, "Reopen breakdown")
			page._move(-1)
			_check(scores.visible and not button.button_pressed, "Restore history on difficulty switch")
			TranslationServer.set_locale("zh_CN")
			button.present({"keys": 4, "primary": "Handstream", "secondary": "", "skills": {}, "ln": 0.0, "msd": 0.0})
			_check(button.disabled and not button.get_node("Summary/MSD").visible and
				not button.get_node("Summary/Separator").visible and
				button.get_node("Summary/Primary").text == "Handstream", "Untranslated fallback without MSD")
	await play._leave_selection()
	print("Selection patterns: %d errors" % _errors)
	quit(_errors)
