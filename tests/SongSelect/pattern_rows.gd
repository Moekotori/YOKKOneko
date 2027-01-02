extends SceneTree
## Exercise visible ratings without a player or an audio device.

var _errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, message: String) -> void:
	if not ok:
		_errors += 1
		push_error(message)

func _run() -> void:
	var home := OS.get_environment("NEKO_ISOLATED_PATTERN").replace("\\", "/").simplify_path()
	if home.is_empty() or not OS.get_user_data_dir().simplify_path().begins_with(home + "/"):
		push_error("Use isolated APPDATA")
		quit(1)
		return
	TranslationServer.set_locale("zh_CN")
	var catalog := preload("res://bridge/SongCatalog.cs").new()
	var mods := preload("res://bridge/ModBridge.cs").new()
	var preview := preload("res://app/WindowsPreview.cs").new()
	var list := preload("res://pages/song_select/carousel.tscn").instantiate()
	for node in [catalog, mods, preview, list]:
		root.add_child(node)
	list.position = (Vector2(root.size) - list.size) / 2
	catalog.SetStarOptions(2, mods, preview)
	catalog.Scan("@builtin", "")
	await catalog.Scanned
	catalog.StarsLoaded.connect(func() -> void: list.update_stars(catalog, 0, 0))
	for keys in [0, 7]:
		catalog.Filter("", keys, 0, 0, -1, -1, 0, -1, false)
		var result: Array = await catalog.Listed
		if result[0] != 2:
			push_error("Expected both bundled songs")
			quit(1)
			return
		list.present(catalog, 2, 0, 0, catalog.Row(0), false, func(_row: Dictionary): return null, [])
		var first: Control = list.get_node("Rows").get_child(0) if keys == 0 else list._active
		var other: Control = list.get_node("Rows").get_child(1) if keys == 0 else list._following
		var deadline := Time.get_ticks_msec() + 1800
		while not other.get_node("Pattern").visible and Time.get_ticks_msec() < deadline:
			await process_frame
		await process_frame
		for card: Control in [first, other]:
			var caption := card.get_node("Pattern")
			_check(caption.is_visible_in_tree(), "Visible difficulty has a pattern")
			print(keys, " ", caption.get_node("Primary").text, " ", caption.get_node("Secondary").text)
			if keys == 0:
				_check(card.get_node("Name").get_rect().end.y <= caption.position.y + 4, "Name above pattern")
				_check(caption.get_rect().end.x < card.get_node("Meter").position.x, "Pattern fits before meter")
			else:
				_check(card.get_node("Artist").get_rect().end.x < caption.position.x, "Credit beside pattern")
		if DisplayServer.get_name() != "headless":
			await RenderingServer.frame_post_draw
			root.get_texture().get_image().save_png("user://rows-%d.png" % keys)
		if keys == 0:
			_check(other.get_node("Pattern/Secondary").text == "patterns.chordstream", "7K secondary")
			var empty: Dictionary = catalog.Level(0, 1)
			empty.erase("primary")
			empty.erase("secondary")
			other.configure(empty, 1, false, false)
			_check(not other.get_node("Pattern").visible, "Recycled row clears labels")
	for keyword in ["StReAm", "Chordstream", "stream keys=7", "pattern=Stream"]:
		catalog.Filter(keyword, 0, 0, 0, -1, -1, 0, -1, true)
		var found: Array = await catalog.Listed
		_check(found[0] == 2, "Both bundled songs match " + keyword)
		if keyword in ["Chordstream", "stream keys=7"] and found[0] == 2:
			_check(catalog.Row(0).standalone and catalog.Level(0, 0).keys == 7, "Only the matched difficulty remains")
	print("Pattern rows: ", _errors, " errors")
	quit(_errors)
