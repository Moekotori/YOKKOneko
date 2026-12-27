extends SceneTree
## Windows selection with bundled charts, silent shared output and an isolated user folder.

var _errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, reason: String) -> void:
	if not ok:
		_errors += 1
		push_error(reason)

func _loaded(button: BaseButton, expanded := false) -> bool:
	# Budget only the request, not scene startup and previous PNG encodes.
	var deadline := Time.get_ticks_msec() + 2000
	while (not button.is_visible_in_tree() or button._profile.is_empty() or
			button._profile.get("dan_pending", false)) and Time.get_ticks_msec() < deadline:
		await process_frame
	if not button.is_visible_in_tree() or button._profile.is_empty():
		_check(false, "Missing pattern estimate")
		return false
	_check(button._profile.skills.size() == 7 and button._profile.msd > 0, "Expected Windows MinaCalc")
	_check(not button._profile.get("mixed_route", "").is_empty(), "Missing Mixed estimate")
	print("Mixed ", button._profile.mixed_route, " ", button._profile.reform, button._profile.regular,
		" | ", button._profile.ln_dan)
	_check(button.button_pressed == expanded and button.get_node("Breakdown").visible == expanded,
		"Selection preserves the user's expansion choice")
	if expanded:
		_check(button.get_node("Breakdown/Radar")._profile == button._profile and
			not button.get_node("Pending").visible, "New profile replaces the placeholder in place")
	var primary := button.get_node("Summary/Primary") as Label
	var key := preload("res://components/difficulty/pattern_names.gd").key(button._profile.primary)
	_check(primary.text == key and primary.atr(primary.text) != key, "Localized primary skill")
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
		await process_frame
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png("user://" + file)

func _reverse(button: BaseButton, scores: Control) -> void:
	var panel := button.get_node("Panel")
	var clip := button.get_node("Breakdown")
	var full: float = clip.get_node("Radar").size.y
	_click(button)
	button._slide.custom_step(0.14)
	var middle: float = panel.offset_bottom
	_check(middle > 0.0 and middle < full and is_equal_approx(clip.size.y, middle) and
		not scores.visible, "Partial reveal clips the full-size radar")
	_click(button)
	_check(is_equal_approx(middle, panel.offset_bottom), "Reversing does not jump")
	button._slide.custom_step(0.04)
	_check(panel.offset_bottom < middle and panel.offset_bottom > 0, "Animated fold")
	_click(button)
	button._slide.custom_step(0.40)
	_check(is_equal_approx(panel.offset_bottom, full) and not scores.visible, "Reopen from partial fold")

func _run() -> void:
	var path := OS.get_environment("NEKO_ISOLATED_PATTERN").replace("\\", "/").simplify_path()
	if path.is_empty() or not ProjectSettings.globalize_path("user://").simplify_path().begins_with(path + "/"):
		push_error("Use a temporary APPDATA and set NEKO_ISOLATED_PATTERN to the same directory")
		quit(1)
		return
	root.mode = Window.MODE_WINDOWED
	root.size = Vector2i(2560, 1440)
	TranslationServer.set_locale("zh_CN")
	var audio := preload("res://app/WindowsAudio.cs").new()
	root.add_child(audio)
	audio.SetGain(0.0)
	var play: Control = load("res://pages/play/play.tscn").instantiate()
	root.add_child(play)
	play.open(audio, {"mode": 0, "id": "", "hz": 0, "frames": 0}, {}, "@builtin")
	var page := play.get_node("Select")
	var button := page.get_node("Surface/Details/Info/Pattern")
	var scores := page.get_node("Surface/Details/Scores")
	var radar := button.get_node("Breakdown/Radar")
	var dans := button.get_node("Breakdown/Radar/Footer/Dans")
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
			_reverse(button, scores)
			await process_frame
			_check(button.get_node("Breakdown").is_visible_in_tree(), "Open 4K breakdown after rate change")
			_check(dans.visible and dans.get_node("Mixed").visible and
				dans.get_node("CourseLabel").text == "pattern.reform" and
				dans.get_node("Course").text == "< Intro 1 low" and
				dans.get_node("LongNote").text == "—", "Sparse LN sample only rates Reform")
			await _capture("pattern-4k.png")
		var height: float = button.get_node("Panel").offset_bottom
		page._move(1)
		_check(page._chart.index != old and button.button_pressed and not scores.visible and
			button.get_node("Pending").is_visible_in_tree() and not button.get_node("Summary").visible and
			radar._labels[1] == "Chordstream" and radar._shape.is_empty() and not dans.visible and
			button.get_node("Panel").offset_bottom == height,
			"Keep the panel open without stale data during selection")
		page.bars.player._skills(old, {"primary": "JackSpeed"})
		_check(button._profile.is_empty(), "Late result rejected")
		if await _loaded(button, true):
			_check(button._profile.keys == 7 and button._profile.skills.has("Chordstream")
				and button._profile.skills.has("Bracketing"), "Original 7K names")
			_check(radar.is_visible_in_tree() and not scores.visible and not button._slide, "No second reveal")
			_check(dans.is_visible_in_tree() and dans.get_node("CourseLabel").text == "pattern.regular" and
				button._profile.reform.is_empty() and button._profile.mixed_route == "Polaris" and
				dans.get_node("Course").text == "< 0 low" and dans.get_node("LongNote").text == "—",
				"7K uses its own Regular course and clears the 4K estimate")
			await _capture("pattern.png")
			TranslationServer.set_locale("en")
			await process_frame
			_check(tr(button.get_node("Summary/Primary").text) == "Stream" and
				tr(button.get_node("Summary/Secondary").text) == "Chordstream", "English skill names")
			_check(dans.tr(dans.get_node("CourseLabel").text) == "Regular Dan" and
				dans.get_node("Course").text == "< 0 low", "Translated 7K course and lower bound")
			var escape := InputEventKey.new()
			escape.keycode = KEY_ESCAPE
			escape.pressed = true
			root.push_input(escape, true)
			escape.pressed = false
			root.push_input(escape, true)
			button._slide.custom_step(0.30)
			_check(scores.visible and not button.button_pressed, "Back restores personal scores")
			await _capture("pattern-folded.png")
			_click(button)
			button._slide.custom_step(0.15)
			_check(button.button_pressed, "Reopen breakdown")
			var opening: float = button._progress
			page._move(-1)
			_check(not scores.visible and button.button_pressed and button._progress == opening,
				"Switching during reveal preserves the animation")
			TranslationServer.set_locale("zh_CN")
			if await _loaded(button, true):
				var profile: Dictionary = button._profile.duplicate()
				profile.merge({"reform": "10 mid/high", "mixed_route": "Azusa+Companella", "dan_numeric": 10.21}, true)
				button.present(profile)
				await process_frame
				_check(dans.get_node("Mixed").visible and button.tooltip_text.contains("10.21") and
					dans.get_node("Course").text == "≈ 10 mid/high" and
					dans.get_global_rect().end.x <= radar.get_global_rect().end.x, "Mixed estimate fits the footer")
				profile.merge({"reform": "Epsilon mid", "ln_dan": "15 mid/high", "ln": 0.8}, true)
				button.present(profile)
				button.motion = false
				_check(button._slide == null and not scores.visible and dans.is_visible_in_tree() and
					dans.get_node("CourseLabel").text == "pattern.reform" and
					dans.get_node("LongNote").text == "≈ 15 mid/high", "Instant 4K LN reveal without motion")
				await _capture("pattern-ln.png")
				var wide: Dictionary = profile.duplicate()
				wide.merge({"reform": "CloverWisp Theta mid/high", "ln_dan": "Hypersovae LN 16 mid/high"}, true)
				button.present(wide)
				await process_frame
				await process_frame
				_check(dans.columns == 3 and radar.get_global_rect().encloses(dans.get_global_rect()),
					"Long Mixed labels keep each rating on its own line")
				button.present(profile)
				page._song(1)
				_check(page._chart.index != old and button.button_pressed and not scores.visible,
					"Song navigation also preserves the panel")
				if await _loaded(button, true):
					page.rate_requested.emit(1.0)
					_check(button.button_pressed and not scores.visible and button._profile.is_empty(),
						"Rate change clears only the values")
					await _loaded(button, true)
				button.invalidate(profile.keys)
				_click(button)
				button.present(profile)
				_check(scores.visible and not radar.is_visible_in_tree() and not button.button_pressed,
					"Folding during analysis wins over the arriving result")
				_click(button)
				button.present({})
				_check(scores.visible and not button.visible, "Empty result releases the preview")
				button.present(profile)
				_check(not scores.visible and radar.is_visible_in_tree(), "Reopen on the next rated chart")
			var rated: Dictionary = button._profile
			var compact := button.get_node("Summary/Dans")
			button.present({"keys": 7, "primary": "JackSpeed", "secondary": "", "skills": {}, "ln": 0.7,
				"msd": 0.0, "regular": "3–4", "ln_dan": "Gamma"})
			_check(button.disabled and scores.visible and compact.is_visible_in_tree() and
				compact.get_node("Course").text == "≈ 3–4" and compact.get_node("LongNote").text == "≈ Gamma"
				and not button.get_node("Summary/Estimate").visible, "7K compact estimates without MSD")
			await _capture("pattern-compact.png")
			button.present({"keys": 4, "primary": "Handstream", "secondary": "", "skills": {}, "ln": 0.0, "msd": 0.0})
			_check(button.disabled and not compact.visible and button.get_node("Summary/Estimate").visible and
				not button.get_node("Summary/MSD").visible and
				not button.get_node("Summary/Separator").visible and
				button.get_node("Summary/Primary").text == "patterns.handstream", "Localized fallback without MSD")
			button.present(rated)
			_check(radar.is_visible_in_tree() and not scores.visible, "Restore after note-only estimates")
			_click(button)
			page._song(-1)
			await _loaded(button)
			_check(scores.visible, "A manual fold persists across songs")
	await play._leave_selection()
	print("Selection patterns: %d errors" % _errors)
	quit(_errors)
