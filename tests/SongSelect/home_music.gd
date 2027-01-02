extends SceneTree
## Windows shared output, muted. Use the same empty directory for APPDATA and NEKO_ISOLATED_LIBRARY.
const JACKET := Color("db416a")
var _errors := 0
var _deadline: int

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, message: String) -> void:
	if not ok:
		push_error(message)
		_errors += 1

func _wait(ready: Callable, message: String) -> bool:
	while not ready.call() and Time.get_ticks_msec() < _deadline:
		await process_frame
	if ready.call():
		return true
	push_error(message)
	quit(1)
	return false

func _has_signal(app: Node) -> bool:
	var data: PackedByteArray = app.read_spectrum()
	return data.size() == 67 and Array(data).max() > 0

func _current_cover(home: Control) -> bool:
	var art: Texture2D = home.get_node("Dusk/Soft/Crop").texture
	if not art or art != home.get_node("Jacket").texture or art != home.player.get_node("Pick/Art/Cover").texture:
		return false
	if home.player.index >= 0:
		return art == home.player.track.cover
	return art.get_image().get_pixel(0, 0).is_equal_approx(JACKET)

func _pack(path: String) -> void:
	var zip := ZIPPacker.new()
	zip.open(path)
	var chart := FileAccess.get_file_as_string("res://assets/audio/blue_signal_4k.osu")
	chart = chart.replace("[TimingPoints]", "[Events]\n0,0,\"jacket.png\",0,0\n\n[TimingPoints]")
	zip.start_file("chart.osu")
	zip.write_file(chart.replace("Title:Blue Signal", "Title:Library test").to_utf8_buffer())
	zip.close_file()
	zip.start_file("blue_signal.ogg")
	zip.write_file(FileAccess.get_file_as_bytes("res://assets/audio/blue_signal.ogg"))
	zip.close_file()
	var image := Image.create(32, 32, false, Image.FORMAT_RGB8)
	image.fill(JACKET)
	zip.start_file("jacket.png")
	zip.write_file(image.save_png_to_buffer())
	zip.close_file()
	zip.close()

func _run() -> void:
	var profile := OS.get_environment("NEKO_ISOLATED_LIBRARY").replace("\\", "/").simplify_path()
	if profile.is_empty() or not OS.get_user_data_dir().begins_with(profile + "/"):
		push_error("Use an isolated APPDATA")
		quit(1)
		return
	root.size = Vector2i(2560, 1440)
	_deadline = Time.get_ticks_msec() + 4800
	create_timer(5.0).timeout.connect(quit.bind(1))
	var cfg := ConfigFile.new()
	cfg.set_value("ui", "muted", true)
	cfg.save("user://home.cfg")
	var scene := load("res://app/windows.tscn") as PackedScene
	var app := scene.instantiate()
	root.add_child(app)
	var home := app.get_node("Home")
	var player: Control = home.player
	var audio := app.get_node("Audio")
	if not await _wait(func(): return app.playing and audio.PositionSeconds() > 0, "No home autoplay"):
		return
	_check(player.muted and player.index >= 0 and home.get_node("Menu/Logo").is_processing(), "Muted autoplay and beat")
	_check(_current_cover(home), "Autoplay uses the selected original's cover")
	var pack := profile.path_join("song.osz")
	_pack(pack)
	var prepared := app.get_node("Play")
	_check(not prepared.visible and not prepared.can_process(), "Inactive picker at startup")
	for source: String in ["@builtin", pack, ""]:
		await app._enter_play(source)
		var page := app.get_node("Play")
		_check(page == prepared and page.can_process() and page.visible, "Reuse the prepared picker")
		var selection := page.get_node("Select")
		var preview: Node = page.preview
		if not await _wait(func(): return preview.Duration() > 0 and audio.Running(), "No preview " + source):
			return
		var title: String = selection._chart.title
		preview.Seek(0.45)
		if not await _wait(func(): return preview.Position() > 10, "Preview seek"):
			return
		var position: float = preview.Position()
		selection.back.emit()
		_check(audio.Running() and audio.PositionSeconds() >= position, "Return stopped or rewound the stream")
		if not await _wait(func(): return home.visible and app.playing and not app._play, "Home did not take over"):
			return
		_check(not page.visible and not page.can_process() and selection._chart.is_empty(), "Parked picker")
		var catalog := page.get_node("Catalog")
		if source == pack:
			_check(catalog.LibrarySummary().charts == 1, "Retain the mounted view for a quick return")
		elif source.is_empty():
			page.get_node("CacheTimeout").timeout.emit()
			_check(not catalog.WatchingSource(pack) and catalog.LibrarySummary().charts == 0, "Release the idle library")
		_check(player.track.title == title and player.get_node("Seek").progress >= 0.44, "Home title and playhead")
		_check((player.index < 0) == (source != "@builtin"), "Identify the original and the archive separately")
		if not await _wait(_current_cover.bind(home), "Wrong background after handoff " + source):
			return
		_check(not player.get_node("Seek").peaks.is_empty(), "Keep the original seek bars on handoff")
		if not await _wait(_has_signal.bind(app), "No PCM spectrum after handoff"):
			return
		_check(home.get_node("Spectrum").texture == null, "Mute hides the live spectrum")
		player.toggle()
		if not await _wait(func(): return app.stream_paused, "Pause after handoff"):
			return
		_check(app.read_spectrum().is_empty(), "Paused output has no spectrum")
		player.seek(0.2)
		if not await _wait(func(): return not app._working, "Paused seek"):
			return
		player.toggle()
		if not await _wait(func(): return app.playing, "Resume from retained file"):
			return
		_check(absf(audio.PositionSeconds() / audio.DurationSeconds() - 0.2) < 0.03, "Resume uses the same audio")
		print("Home continued ", title, " at ", position, " s")
	await app._enter_play()
	var restored := app.get_node("Play/Select")
	if not await _wait(func(): return not restored._chart.is_empty(), "Reopen after cache expiry"):
		return
	_check(restored._chart.title == "Library test", "Restore the saved archive after cache expiry")
	app.queue_free()
	await process_frame
	var restart := scene.instantiate()
	root.add_child(restart)
	if not await _wait(func(): return restart.playing, "No autoplay after restart"):
		return
	var replay: Control = restart.get_node("Home").player
	_check(replay.track.title == "Library test" and replay.index == -1, "Random autoplay uses cached source")
	if not await _wait(_current_cover.bind(restart.get_node("Home")), "Wrong background on cached autoplay"):
		return
	if not await _wait(_has_signal.bind(restart), "No PCM on cached autoplay"):
		return
	_check(restart.get_node("Home/Spectrum").texture == null, "Respect saved mute on restart")
	replay.select(1)
	if not await _wait(func(): return not restart._working and restart.playing, "Switch back to originals"):
		return
	_check(restart.duration_seconds() > 34, "Switched to Waterfall")
	_check(_current_cover(restart.get_node("Home")), "Switched background to Waterfall")
	await restart._enter_play()
	var picker := restart.get_node("Play/Select")
	if not await _wait(func(): return not picker._chart.is_empty(), "Rapid return selection"):
		return
	picker.back.emit()
	if not await _wait(func(): return restart.playing and not restart._play, "Rapid return during debounce"):
		return
	_check(replay.track.title == "Library test", "Rapid return kept the first selection")
	restart.queue_free()
	await process_frame
	print("Home music: %d errors" % _errors)
	quit(int(_errors != 0))
