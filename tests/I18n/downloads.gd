extends SceneTree
## A live queue and an oversized pack, without network access.

var _errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _run() -> void:
	root.size = Vector2i(2560, 1440)
	var transfer := preload("res://pages/downloads/transfer.tscn").instantiate()
	var offer := preload("res://pages/downloads/offer.tscn").instantiate()
	var offline := preload("res://../tests/SongSelect/download_fixture.gd").new(null)
	root.add_child(offline)
	root.add_child(transfer)
	transfer.bind(offline)
	transfer.size = Vector2(506, 68)
	root.add_child(offer)
	offer.size = Vector2(760, 175)
	offer.fit(2, 175, false)
	offer.present({"game": "OsuPacks", "title": "Today", "credit": "Neko", "tag": "S1",
		"songs": 45, "pack_type": "keyboard", "status": "qualified", "summary": "3.8 GiB", "oversized": true,
		"maps": [], "keys": "", "file": "", "installed": false}, false)
	transfer.motion = false
	transfer._changed([{"key": "a", "title": "Today", "problem": "", "canceling": false},
		{"key": "b", "title": "Blue Signal", "problem": "", "canceling": false}])
	transfer._progress(256, 256, true, "Mirror A")
	transfer.show_queue()
	var rows := transfer.get_node("Queue").get_node("%Rows") as Container
	var first := rows.get_child(0)
	for locale in ["ja", "ko", "en", "zh_CN"]:
		TranslationServer.set_locale(locale)
		await process_frame
		var progress := "Mirror A  ·  " + tr("download.checking")
		_check(transfer.get_node("%Status").text == progress, "Transfer state")
		_check(transfer.get_node("%Open").tooltip_text == "Today\n" + progress, "Queue hint")
		_check(first.get_node("%State").text == progress, "Active row")
		_check(first.get_node("Remove").accessibility_name == tr("download.cancel") + " Today", "Cancel label")
		_check(transfer.states() == {"a": "downloading", "b": "queued"}, "Queue changed")
		var caption := tr("download.songs") % 45 + "   ·   " + tr("download.keyboard")
		_check(offer.get_node("Text/Artist").text == caption, "Pack type and count")
		_check(offer.tooltip_text.begins_with("Today\n" + caption), "Pack hint")
		_check(offer.accessibility_name.contains(tr("download.web_only")), "Pack limit")
		var action := offer.get_node("Fetch") as BaseButton
		_check(action.atr(action.accessibility_name) == tr("download.source"), "Pack link label")
		var rank := offer.get_node("Stats/Status") as Label
		_check(rank.atr(rank.text) == tr("Qualified") and offer.accessibility_name.contains(tr("Qualified")), "Status badge")
	transfer._changed([{"key": "c", "title": "Today", "problem": "browser_timeout",
		"browser_retry": true, "context": "7K  3.58 – 12.36", "canceling": false}])
	# Headless displays have no physical dimensions. Exercise a narrow usable popup.
	rows.get_window().size = Vector2i(510, 310)
	var messages := (load("res://i18n/en.po") as Translation).get_message_list()
	for locale in ["en", "ko", "ja", "zh_CN"]:
		TranslationServer.set_locale(locale)
		await process_frame
		await process_frame
		var summary := transfer.get_node("%Status") as Label
		_check(summary.text == tr("download.brief.browser_timeout"), "Short error")
		_check(transfer.get_node("%Open").tooltip_text.ends_with(tr("download.browser_timeout")), "Full error")
		var problem := rows.get_child(0).get_node("%State") as Label
		_check(problem.size.x >= 184, "Retry button squeezed the queue title")
		_check(problem.get_visible_line_count() == problem.get_line_count(), "Clipped recovery message")
		_check(problem.atr(problem.text) == tr("download.browser_timeout"), "Queue recovery steps")
		var font := summary.get_theme_font("font")
		var px := summary.get_theme_font_size("font_size")
		for key: String in messages:
			if key.begins_with("download.brief."):
				var width := font.get_string_size(tr(key), HORIZONTAL_ALIGNMENT_LEFT, -1, px).x
				_check(width <= summary.size.x, key + " overlaps browser retry")
	transfer.get_node("Queue").hide()
	offer.reset()
	offer.queue_free()
	transfer.queue_free()
	offline.queue_free()
	await process_frame
	print("i18n downloads: %d errors" % _errors)
	quit(1 if _errors else 0)

func _check(valid: bool, message: String) -> void:
	if not valid:
		_errors += 1
		printerr(TranslationServer.get_locale(), " ", message)
