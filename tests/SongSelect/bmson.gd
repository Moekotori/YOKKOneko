extends SceneTree
## Isolated, silent Windows check using two audio-free MP4 files of different sizes.
func _initialize() -> void:
	_run.call_deferred()

func _run() -> void:
	if not OS.has_environment("NEKO_ISOLATED_ROUND") or not OS.has_environment("NEKO_MOVIE_FIXTURES"):
		printerr("Isolate APPDATA and set NEKO_ISOLATED_ROUND and NEKO_MOVIE_FIXTURES")
		quit(1)
		return
	var folder := OS.get_environment("NEKO_MOVIE_FIXTURES")
	var pcm := PackedByteArray()
	pcm.resize(48000)
	var sample := AudioStreamWAV.new()
	sample.format = AudioStreamWAV.FORMAT_16_BITS
	sample.mix_rate = 8000
	sample.data = pcm
	sample.save_to_wav(folder.path_join("quiet.wav"))
	var path := folder.path_join("switch.bmson")
	var file := FileAccess.open(path, FileAccess.WRITE)
	file.store_string("""{"version":"1.0.0","info":{"title":"Cuts","init_bpm":120,"mode_hint":"beat-7k"},
		"sound_channels":[{"name":"quiet.wav","notes":[{"x":8,"y":0},{"x":1,"y":240,"c":true},{"x":7,"y":960,"c":true}]}],
		"bga":{"bga_header":[{"id":1,"name":"one.mp4"},{"id":2,"name":"two.mp4"}],
		"bga_events":[{"id":1,"y":0},{"id":2,"y":240},{"id":1,"y":480}],
		"layer_events":[{"id":2,"y":0},{"id":99,"y":240}]}}""")
	file.close()
	var limit := Time.get_ticks_msec() + 7000
	var app := load("res://app/windows.tscn").instantiate() as Node
	root.add_child(app)
	app.get_node("Home")._level(0.0, true, false)
	await app._enter_play(path)
	var page := app.get_node("Play")
	var selection := page.get_node("Select")
	while (selection._chart.is_empty() or selection._busy()) and Time.get_ticks_msec() < limit:
		await process_frame
	if selection._chart.get("layout") != "7K+1S" or selection._chart.get("format") != "BMSON":
		printerr("Missing BMSON selection ", selection._chart)
		quit(1)
		return
	page._begin(selection._chart.index, selection._chart)
	var movie := page.get_node("Movie") as TextureRect
	var layer := page.get_node("LayerMovie") as TextureRect
	var widths: Array[int] = []
	var layered := false
	while Time.get_ticks_msec() < limit and page._state not in ["error", "results"]:
		await process_frame
		if movie.visible and movie.texture:
			var width := movie.texture.get_width()
			if widths.is_empty() or widths.back() != width:
				widths.append(width)
			if layer.visible and layer.texture and layer.texture.get_width() == 128:
				layered = true
			if widths.size() >= 3:
				break
	var ok := widths == [96, 128, 96] and layered and not layer.visible
	print("BMSON movie widths ", widths, ", overlay ", layered, ", state ", page._state)
	if not ok:
		printerr(page.get_node("Overlay/Card/Details").text)
	if page._state == "playing":
		page.get_node("Round").Leave()
		while page._state != "select" and Time.get_ticks_msec() < limit:
			await process_frame
		ok = ok and movie.texture == null and layer.texture == null
	quit(0 if ok else 1)
