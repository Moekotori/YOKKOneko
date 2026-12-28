extends SceneTree
## Exercise real .osr failures without probing installed clients or opening audio.
## Run with APPDATA and NEKO_ISOLATED_LIBRARY set to the same temporary directory.

const IssueText := preload("res://components/issue_text.gd")
const WRONG_MODE := "月 · [b]100%s.osr"
const TRUNCATED := "issue.system.file.osr"
var _errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, description: String) -> void:
	if not ok:
		_errors += 1
		push_error(TranslationServer.get_locale() + " " + description)

func _fixture(filename: String, mode: int) -> String:
	var path := "user://" + filename
	var file := FileAccess.open(path, FileAccess.WRITE)
	file.store_8(mode)
	file.close()
	return ProjectSettings.globalize_path(path)

func _run() -> void:
	var profile := OS.get_environment("NEKO_ISOLATED_LIBRARY").replace("\\", "/").simplify_path()
	if profile.is_empty() or not OS.get_user_data_dir().begins_with(profile + "/"):
		printerr("Use an isolated APPDATA and NEKO_ISOLATED_LIBRARY for the replay fixtures")
		quit(1)
		return
	root.size = Vector2i(2560, 1440)
	var catalog := preload("res://bridge/SongCatalog.cs").new()
	var replays := preload("res://pages/song_select/replays/library.tscn").instantiate()
	var result := preload("res://pages/play/result_card.tscn").instantiate()
	var output := preload("res://components/audio_output/output.tscn").instantiate()
	var tools := preload("res://components/studio_sheet.tscn").instantiate()
	for node in [catalog, result, output, tools, replays]:
		root.add_child(node)
	replays.bind(catalog, tools)
	replays.schedule()
	var files := PackedStringArray([_fixture(WRONG_MODE, 0), _fixture(TRUNCATED, 3)])
	replays.import_files(files, false)
	var deadline := Time.get_ticks_msec() + 2500
	while replays.get_node("%Records").Busy and Time.get_ticks_msec() < deadline:
		await process_frame
	for path in files:
		DirAccess.remove_absolute(path)
	var report: Dictionary = replays.get_node("Sync").report
	_check(report.get("skipped", 0) == 2 and report.get("issues", []).size() == 2, "Replay report " + str(report))
	var dialog: AcceptDialog = replays.get_node("IssuesDialog")
	var issues: Button = replays._options.get_node("%Issues")
	_check(tools.visible and issues.visible, "Missing import failure details")
	issues.pressed.emit()
	var line := JSON.stringify(["issue.quaver.yaml", "87"])
	var nested := JSON.stringify(["issue.file", "青 · 50% {0} \"mix\".qua", line])
	result.present({}, false, "", nested)
	output.report(JSON.stringify(["issue.audio.open", "audio.shared", "issue.audio.result.queue", "0x80004005", "9"]))
	for locale in ["zh_CN", "en", "ko", "ja", "zh_CN"]:
		TranslationServer.set_locale(locale)
		await process_frame
		await process_frame
		var listing := dialog.get_node("Report") as RichTextLabel
		var rows := listing.get_parsed_text()
		_check(dialog.visible and listing.size.x > 300 and listing.size.y > 100, "Report not visible")
		var close := dialog.get_ok_button()
		_check(close.size.y >= 44 and not close.get_global_rect().intersects(listing.get_global_rect()),
			"Close button covers text or is too small")
		_check(rows.contains(WRONG_MODE + " · " + tr("issue.osu.replay")), "Wrong mode " + rows)
		_check(rows.contains(TRUNCATED + " · " + tr("issue.replay.corrupt")), "Truncated recording " + rows)
		var details: Label = result.get_node("Details")
		_check(details.text == "青 · 50% {0} \"mix\".qua · " + tr("issue.quaver.yaml") % "87", "File + line")
		_check(details.tooltip_text == details.text and details.get_visible_line_count() >= details.get_line_count(),
			"Clipped result details")
		var sound := tr("issue.audio.open") % [tr("audio.shared"), tr("issue.audio.result.queue"), "0x80004005", "9"]
		_check(output.get_node("%Status").text == sound, "Backend details")
		_check_messages()
	replays._started()
	_check(not dialog.visible and not issues.visible, "Stale report after restart")
	replays.release()
	var details := result.get_node("Details")
	var tap := InputEventScreenTouch.new()
	tap.pressed = true
	details._gui_input(tap)
	await process_frame
	var popup := details.get_node("IssueDialog") as AcceptDialog
	_check(popup.visible and popup.get_node("Report").text == details.text, "Tap for full message")
	details.display(nested)
	_check(popup.visible, "Re-emitting the same status dismissed the report")
	details.display("select.loading")
	_check(not popup.visible and details.mouse_filter == Control.MOUSE_FILTER_IGNORE, "Stale detail window")
	print("i18n issues: 2 .osr fixtures, 4 locales, %d errors" % _errors)
	quit(1 if _errors else 0)

func _check_messages() -> void:
	var warning := JSON.stringify(["issue.sim.difficulty", "3", "issue.system.short"])
	var first := JSON.stringify(["library.dropped", "2", "1"])
	var joined := JSON.stringify(["issue.join", first, warning])
	var summary := tr("library.dropped").format(["2", "1"])
	var problem := tr("issue.sim.difficulty") % ["3", tr("issue.system.short")]
	_check(IssueText.render(joined) == tr("issue.join") % [summary, problem], "Scan issues")
	var exclusive := JSON.stringify(["audio.exclusive_failed", "audio.exclusive_busy"])
	_check(IssueText.render(exclusive) == tr("audio.exclusive_failed").format([tr("audio.exclusive_busy")]),
		"Exclusive output issue")
	var stopped := JSON.stringify(["audio.stopped", "80004005", "10"])
	_check(IssueText.render(stopped) == tr("audio.stopped").format(["80004005", "10"]), "Stopped audio")
	var unknown := JSON.stringify(["issue.audio.open", "ASIO", "985", "0x10", "7"])
	_check(IssueText.render(unknown) == tr("issue.audio.open") % ["ASIO", "985", "0x10", "7"], "Device codes")
	for invalid in ['["issue.file"', '["issue.file","a"]', '["issue.join",{},0]', "issue.missing_reason", "raw error"]:
		_check(IssueText.render(invalid) == tr("issue.system.fallback"), "Unexpected raw data " + invalid)
