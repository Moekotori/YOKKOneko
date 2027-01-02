extends SceneTree
## Import the same synthetic content through the home and song-select windows.

func _initialize() -> void:
	_run.call_deferred()

func _run() -> void:
	var profile := OS.get_environment("NEKO_ISOLATED_DAN").replace("\\", "/").simplify_path()
	if profile.is_empty() or not ProjectSettings.globalize_path("user://").simplify_path().begins_with(profile + "/"):
		push_error("Use an isolated APPDATA and NEKO_ISOLATED_DAN")
		quit(1)
		return
	var app := load("res://app/windows.tscn").instantiate() as Node
	root.add_child(app)
	app.get_node("Home")._level(0.0, true, false)
	var end := Time.get_ticks_msec() + 5000
	var path := ProjectSettings.globalize_path("res://../tests/Dans/fixtures/mixed.").simplify_path()
	for ext in ["7z", "rar"]:
		root.files_dropped.emit(PackedStringArray([path + ext]))
		while Time.get_ticks_msec() < end:
			await process_frame
			if not app._play:
				continue
			var page := app.get_node("Play/Select")
			var catalog := app.get_node("Play/Catalog")
			if not page._busy() and catalog.ActiveSource().ends_with("." + ext) and page._count == 2:
				break
		if Time.get_ticks_msec() >= end:
			push_error("Failed to drop " + ext)
			quit(1)
			return
	print("Home 7z and song-select RAR imports passed")
	app.queue_free()
	await process_frame
	quit(0)
