extends SceneTree
## Judge the same short fixture under every profile without opening an audio device.

const ART := preload("res://assets/home/blue-signal.png")
const Sample := preload("res://dev/ResultSample.cs")
var _errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(value: bool, message: String) -> void:
	if not value:
		_errors += 1
		push_error(message)

func _run() -> void:
	root.mode = Window.MODE_WINDOWED
	root.size = Vector2i(2560, 1440)
	var overlay := preload("res://pages/play/results/overlay.tscn").instantiate()
	root.add_child(overlay)
	var sample := Sample.new()
	var card: Control = overlay.get_node("Card")
	TranslationServer.set_locale("zh_CN")
	var result: Dictionary = sample.Play("OsuLazer")
	overlay.present(result, "", ART, false)
	_check_backdrop(overlay, result)
	var summary_label: Label = card.get_node("Grades/Summary")
	var timing: Control = card.get_node("Timing")
	_check(not summary_label.visible and summary_label.text.is_empty(), "No redundant judgement footer")
	_check(timing.get_node("Plot").histogram == result.histogram and
			timing.get_node("Early").text == tr("results.early") % result.early and
			timing.get_node("Late").text == tr("results.late") % result.late and
			timing.get_node("Median").text == tr("results.median") % result.median, "Timing snapshot")
	var full_height := timing.size.y
	await _capture("results")
	var long_chart := result.duplicate()
	long_chart.merge({"early": 98765, "late": 210, "median": 0}, true)
	timing.present(long_chart)
	_check(timing.get_node("Median").text == tr("results.median") % 0 and
			timing.get_node("Early").text == tr("results.early") % 98765, "Long chart and zero median")
	_check_labels(timing, "long chart")
	timing.present(result)
	_check(root.size == Vector2i(2560, 1440), "Expected 2K preview")
	for style in sample.Styles():
		result = sample.Play(style)
		overlay.present(result, "", ART, false)
		await process_frame
		var rows: Control = card.get_node("Grades/Rows")
		var total := 0
		var index := 0
		var empty_presses := 0
		for row: Dictionary in result.grades:
			if row.get("extra", false):
				if row.grade == "MISS":
					empty_presses = row.count
				continue
			var view := rows.get_child(index)
			_check(view.visible and view.get_node("Name").text == row.grade and
					view.get_node("Count").text == str(row.count), style + " incorrect grade")
			total += row.count
			index += 1
		_check(total == result.judged and result.total == result.resolved, style + " incomplete totals")
		_check(rows.get_children().filter(func(item): return item.visible).size() == index, style + " stale grades")
		_check(card.get_node("Grades/Rule").text == result.judgement, style + " wrong profile")
		_check(card.get_node("Metrics/Breaks").text == str(result.miss), style + " wrong mistake count")
		_check(not summary_label.text.contains(tr("results.resolved") % [result.resolved, result.total]),
				style + " redundant judgement count")
		if summary_label.visible:
			_check(timing.size.y < full_height and summary_label.get_global_rect().end.y <=
					timing.get_global_rect().position.y, style + " extra statistics overlap timing")
		else:
			_check(timing.size.y == full_height, style + " unused judgement footer space")
		if style == "OsuStable":
			_check(rows.get_child(4).get_node("Window").text.begins_with("−"), "stable early-only 50")
		if style.begins_with("O2Jam"):
			_check(rows.get_child(0).get_node("Window").text == tr("results.by_bpm"), style + " fixed instead of BPM")
		if style == "Ez2Ac":
			_check(card.get_node("Grades/Summary").text.contains(str(result.score_details[0])), "FNEX base points")
		if style == "Bms5" or style == "Bms7":
			_check(card.get_node("Grades/Summary").text.contains("EX  %d" % result.ex_score), "Missing BMS EX")
			var summary: String = card.get_node("Grades/Summary").text
			_check(empty_presses > 0 and summary.contains(tr("results.empty_press") % empty_presses),
					style + " missing empty presses in " + summary)
	await _layouts(overlay, sample)
	await _states(overlay, sample)
	print("Results: %d styles, %d errors" % [sample.Styles().size(), _errors])
	quit(int(_errors != 0))

func _check_backdrop(overlay: Control, result: Dictionary) -> void:
	var art: TextureRect = overlay.get_node("Art")
	var rank: Control = overlay.get_node("Card/Rank")
	_check(art.texture == ART and rank.modulate.a == 1.0, "Instant backdrop and rank")
	_check(art.visible and overlay.get_node("Soft/Crop").texture == ART and
			overlay.get_node("Card/Chart/Artwork").texture == ART, "Soft backdrop and sharp chart artwork")
	overlay.present(result, "", null, true)
	_check(art.texture != ART and art.texture != null, "Fallback backdrop")
	_check(rank.modulate.a == 0.0, "Rank starts faded out")
	overlay.set_cover(ART)
	_check(art.texture == ART and overlay.get_node("Card/Chart/Cover").texture == ART, "Late cover update")
	overlay.hide()
	_check(rank.modulate.a == 1.0 and art.texture == null, "Interrupted reveal settles and releases art")
	overlay.show()
	overlay.present(result, "", ART, false)

func _layouts(overlay: Control, sample: RefCounted) -> void:
	var card := overlay.get_node("Card")
	root.size = Vector2i(1280, 720)
	var data: Dictionary = sample.Replay()
	data.merge({"title": "水面に映る空と星の記憶 / Beyond a distant sky (Extended 100% Mix)",
			"artist": "波音 feat. 蒼", "creator": "YOKKO", "format": "Etterna", "version": "Challenge",
			"from_replay": true, "player": "Kite", "watched": true, "star_system": "Etterna MSD",
			"stars": 24.56, "unit": "msd", "offset_ms": -10}, true)
	_check(data.mines == 3 and data.avoided == 17 and data.judged + 20 == data.total, "Etterna mine accounting")
	overlay.present(data, "", preload("res://assets/home/waterfall-cute.png"), true)
	overlay.get_node("Entrance").finish()
	for locale in ["en", "ja", "ko", "zh_CN"]:
		TranslationServer.set_locale(locale)
		await process_frame
		await process_frame
		_check(card.get_node("Chart/Status").text.contains("Kite"), locale + " missing replay author")
		_check(card.get_node("Chart/Stats").text.contains("StepMania"), locale + " missing SM source")
		_check(card.get_node("Grades/Summary").text.contains("DROP  4") and
				card.get_node("Grades/Summary").text.contains("MINE  3"), locale + " hidden penalties")
		_check(card.get_node("Continue").text == "play.rewatch" and not tr("play.rewatch").contains("%"),
			locale + " replay action without shortcut")
		for name in ["Return", "BoardSwitch", "Analysis", "Continue"]:
			var button: Button = card.get_node(name)
			var room := button.size.x - button.get_theme_stylebox("normal").get_minimum_size().x
			var caption := button.get_theme_font("font").get_multiline_string_size(button.tr(button.text),
					HORIZONTAL_ALIGNMENT_LEFT, -1, button.get_theme_font_size("font_size"))
			_check(caption.x <= room + 1 and caption.y <= button.size.y, locale + " clipped " + name)
		_check_labels(card, locale)
		if locale == "en":
			await _capture("results-replay")

func _states(overlay: Control, sample: RefCounted) -> void:
	var card := overlay.get_node("Card")
	var data: Dictionary = sample.Play("Bms7")
	var layouts := {"Malody": "4K", "Quaver": "7K", "PMS": "9K", "BMSON": "5K AUTO-SCR", "BMS": "14K+2S"}
	for source: String in layouts:
		data.format = source
		data.layout = layouts[source]
		overlay.present(data, "", null, false)
		_check(card.get_node("Chart/Stats").text.contains(source), source + " missing source")
		_check(card.get_node("Chart/Difficulty").text.begins_with(data.layout), source + " wrong key layout")
		_check(not card.get_node("Chart/Status").text.contains("Kite"), source + " stale replay player")
	var rotation: Control = overlay.get_node("Rotation")
	var choices: Array[Dictionary] = []
	for reason in ["near", "weak", "fresh"]:
		choices.append({"reason": reason, "focus": "", "level": 5.76, "layout": "7K",
				"title": "Blue Signal", "artist": "YOKKO", "version": "Overdrive"})
	overlay.fit_safe_area(Vector2(48, 20), Vector2(24, 32))
	rotation.show()
	rotation.get_node("Source").Offered.emit(choices)
	await process_frame
	await process_frame
	var sheet: Rect2 = card.get_global_rect()
	var next := rotation.get_global_rect()
	_check(sheet.end.y <= next.position.y and next.end.y <= overlay.size.y - 32 and
			sheet.position.x >= 48 and sheet.position.y >= 20, "Safe area and rotation spacing")
	rotation.dismiss()
	overlay.fit_safe_area(Vector2.ZERO, Vector2.ZERO)
	data.merge({"practice": true, "from": 12500, "to": 34000, "title": "长标题测试".repeat(11)}, true)
	overlay.present(data, "", ART, false)
	await process_frame
	_check(card.get_node("Chart/Title").get_visible_line_count() == 2, "Long title should use two lines")
	_check(card.get_node("Chart/Stats").text.contains("0:12.500 – 0:34.000") and
			card.get_node("Metrics/Comparison").text == tr("studio.unsigned"), "Practice bounds or scoring")
	data.merge({"failure": "Health", "practice": false, "score": 0, "resolved": 1, "hits": 0,
			"title": "Blue Signal", "score_warning": "score", "warning": "replay"}, true)
	overlay.present(data, "", null, false)
	_check(card.failed and card.get_node("Rank").accessibility_name == "F" and
			not card.get_node("Grades/Summary").text.contains(tr("results.resolved") % [1, data.total]), "Early failure")
	_check(card.get_node("Timing/Plot").histogram.is_empty() and not card.get_node("Timing/Early").visible and
			not card.get_node("Timing/Late").visible and card.get_node("Timing/Median").text == tr("trial.timing"),
			"Stale hit samples")
	var issues: String = card.get_node("Metrics/Comparison").text
	_check(issues.contains(tr("studio.score_failed")) and issues.contains(tr("studio.trace_failed")), "Save failures")
	_failure_motion(overlay, data)
	overlay.present({}, "error", null, false)
	_check(not overlay.get_node("Art").visible and overlay.get_node("Soft/Crop").texture == null,
			"Keep art behind errors subdued")
	_check(not card.get_node("Chart").visible and not card.get_node("Grades").visible and
			card.get_node("Score").text.is_empty() and card.get_node("Return").visible, "Stale score after error")
	overlay.hide()
	_check(overlay.get_node("Art").texture == null, "Jacket held after return")

func _failure_motion(overlay: Control, data: Dictionary) -> void:
	var card := overlay.get_node("Card")
	var notice: Control = overlay.get_node("Failure")
	var player: AnimationPlayer = overlay.get_node("Entrance")
	var art: ShaderMaterial = overlay.get_node("Art").material
	var retry: Rect2 = card.get_node("Continue").get_global_rect()
	_check(not notice.visible and not player.is_playing() and card.modulate.a == 1.0, "Motion off skips the notice")
	data.practice = true
	overlay.present(data, "", ART, true)
	_check(not notice.visible and player.current_animation == "reveal" and
			card.failed and card.get_node("Heading").text == "play.results" and
			card.get_node("Board/Header/Notice").text != "mods.fail.Health", "Health goes straight to results")
	data.failure = "SuddenDeath"
	overlay.present(data, "", ART, true)
	player.advance(0.32)
	_check(notice.visible and notice.get_node("Reason").text == "mods.fail.SuddenDeath" and
			card.modulate.a == 0.0 and art.get_shader_parameter("settle") == 0.0, "Cause precedes practice results")
	var key := InputEventKey.new()
	key.pressed = true
	key.keycode = KEY_SPACE
	_check(overlay.skip_failure(key) and not notice.visible and not player.is_playing() and
			not overlay.skip_failure(key), "Only the first confirm skips the notice")
	_check(card.modulate.a == 1.0 and art.get_shader_parameter("settle") == 1.0, "Skipping restores the sheet")
	data.failure = "Perfect"
	overlay.present(data, "", ART, true)
	player.advance(0.28)
	_check(notice.get_node("Reason").text == "mods.fail.Perfect", "Each failure uses its own reason")
	var actions := []
	card.analysis_requested.connect(func() -> void: actions.append("report"), CONNECT_ONE_SHOT)
	for down in [true, false]:
		var click := InputEventMouseButton.new()
		click.button_index = MOUSE_BUTTON_LEFT
		click.pressed = down
		click.position = card.get_node("Inspect").get_global_rect().get_center()
		root.push_input(click, true)
	_check(not notice.visible and actions.is_empty(), "A click skips without opening analysis underneath")
	overlay.present(data, "", ART, true)
	var tap := InputEventScreenTouch.new()
	tap.position = card.get_node("Inspect").get_global_rect().get_center()
	tap.pressed = true
	root.push_input(tap, true)
	tap.pressed = false
	root.push_input(tap, true)
	_check(not notice.visible and actions.is_empty(), "Touch skips the notice without passing through")
	overlay.present(data, "", ART, true)
	key.keycode = KEY_DOWN
	_check(not overlay.skip_failure(key) and not notice.visible and card.navigate(key) and
			card.get_node("Continue").has_focus(), "Down selects retry even during the notice")
	overlay.present(data, "", ART, true)
	player.advance(0.8)
	_check(not notice.visible and card.modulate.a > 0.0 and card.modulate.a < 1.0 and
			card.get_node("Grades").modulate.a > card.get_node("Timing").modulate.a and
			card.get_node("Continue").get_global_rect() == retry, "Statistics follow the score with a fixed retry target")
	overlay.hide()
	_check(not player.is_playing() and card.get_node("Rank").scale == Vector2.ONE and
			card.get_node("Timing").modulate.a == 1.0, "Retry interrupts and clears the reveal")
	overlay.show()
	data.from_replay = true
	overlay.present(data, "", ART, true)
	_check(not notice.visible and player.current_animation == "reveal", "Replay keeps its usual reveal")

func _check_labels(node: Node, locale: String) -> void:
	if node is Label and node.is_visible_in_tree() and node.text:
		var value: String = node.tr(node.text) if node.auto_translate_mode != Node.AUTO_TRANSLATE_MODE_DISABLED else node.text
		var width: float = node.get_theme_font("font").get_string_size(value, HORIZONTAL_ALIGNMENT_LEFT,
				-1, node.get_theme_font_size("font_size")).x
		if node.autowrap_mode == TextServer.AUTOWRAP_OFF:
			_check(width <= node.size.x + 1, "%s %s '%s' needs %s, width %s" % [locale, node.name, value, width, node.size.x])
		else:
			_check(node.get_line_count() <= node.get_visible_line_count(), locale + " clipped " + node.name)
	for child in node.get_children():
		_check_labels(child, locale)

func _capture(label: String) -> void:
	var directory := OS.get_environment("NEKO_RESULT_SCREEN")
	if directory.is_empty() or DisplayServer.get_name() == "headless":
		return
	for i in 3:
		await process_frame
	await RenderingServer.frame_post_draw
	var path := directory.path_join(label + ".png")
	_check(root.get_texture().get_image().save_png(path) == OK, "capture " + path)
