extends SceneTree
## Windows only. Run in an empty, isolated APPDATA. Simulate a completed archive
## arriving between search and install to test the real store and menu without a network.
const LINK := "https://packages.example.invalid/key.mcz"
const SOURCE := "user://song-select"
const CHART := """{"meta":{"mode":0,"mode_ext":{"column":4},"song":{"title":"Silent Key","artist":"Fixture"}},
 "time":[{"beat":[0,0,1],"bpm":120}],
 "note":[{"beat":[0,0,1],"type":1,"sound":"silent.wav"},{"beat":[1,0,1],"column":0}]}"""

func _initialize() -> void:
	_run.call_deferred()

func _run() -> void:
	if OS.get_environment("NEKO_ISOLATED_ROUND") != "1" or DirAccess.dir_exists_absolute(SOURCE):
		printerr("Use an empty isolated APPDATA and set NEKO_ISOLATED_ROUND=1")
		quit(1)
		return
	var app := load("res://app/windows.tscn").instantiate() as Node
	root.add_child(app)
	var home := app.get_node("Home")
	home._level(0.0, true, false)
	home.downloads_opened.connect(func(page: Control) -> void: page.get_node("%Games").present("Malody"))
	home._open_downloads()
	var page := home.get_child(-1)
	var bridge := page.get_child(0)
	var query := page.get_node("%Filters").query as LineEdit
	query.text = LINK
	query.text_submitted.emit(LINK)
	var result: Array = await bridge.Results
	if result[0].size() != 1 or result[0][0].installed or result[0][0].game != "Malody":
		printerr("Could not resolve the test link ", result)
		quit(1)
		return
	var key: String = result[0][0].key
	if key != "malody-" + LINK.sha256_text().left(24).to_upper() or not _package(key):
		printerr("Could not create the silent test package")
		quit(1)
		return
	page._install(0)
	var saved: Array = await bridge.Saved
	var sources: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(SOURCE + "/sources.json"))
	if not page.visible or saved[3] or saved[0] != key or saved[1].is_empty() or sources.get("Focus") != saved[1]:
		printerr("Download did not persist its selection while the page was open")
		quit(1)
		return
	await process_frame
	page._close(false)
	var limit := Time.get_ticks_msec() + 4500
	while Time.get_ticks_msec() < limit:
		await process_frame
		var select := app.get_node_or_null("Play/Select")
		if select and not select._busy() and select._chart.get("title") == "Silent Key" and select._chart.get("layout") == "4K":
			print("Downloads: registered before close, Home -> Downloads -> Select focused Silent Key 4K")
			quit(0)
			return
	printerr("The imported chart was not selected")
	quit(1)

func _package(key: String) -> bool:
	var folder := ProjectSettings.globalize_path(SOURCE + "/Downloads/" + key)
	if DirAccess.make_dir_recursive_absolute(folder) != OK:
		return false
	var pcm := PackedByteArray()
	pcm.resize(48000)
	var sample := AudioStreamWAV.new()
	sample.format = AudioStreamWAV.FORMAT_16_BITS
	sample.mix_rate = 8000
	sample.data = pcm
	if sample.save_to_wav("user://silent.wav") != OK:
		return false
	var pack := ZIPPacker.new()
	if pack.open(folder.path_join("Silent Key.mcz")) != OK:
		return false
	pack.start_file("chart.mc")
	pack.write_file(CHART.to_utf8_buffer())
	pack.close_file()
	pack.start_file("silent.wav")
	pack.write_file(FileAccess.get_file_as_bytes("user://silent.wav"))
	pack.close_file()
	return pack.close() == OK
