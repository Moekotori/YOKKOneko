extends SceneTree
## Three real play screens at the same autoplay chord, in an isolated profile.

const DeckChoice := preload("res://../tests/Skins/deck_choice.gd")

var deadline: int
var page: Node
var out: String
var dual := OS.has_environment("NEKO_DECK_DP")

func _initialize() -> void:
	_run.call_deferred()

func _fixture() -> String:
	var folder := OS.get_user_data_dir().path_join("decks")
	DirAccess.make_dir_recursive_absolute(folder)
	DirAccess.copy_absolute(ProjectSettings.globalize_path("res://assets/home/blue-signal.png"), folder.path_join("sky.png"))
	var sample := AudioStreamWAV.new()
	sample.format = AudioStreamWAV.FORMAT_16_BITS
	sample.mix_rate = 8000
	var pcm := PackedByteArray()
	pcm.resize(1600)
	sample.data = pcm
	sample.save_to_wav(folder.path_join("quiet.wav"))
	var path := folder.path_join("orbit.bme")
	var file := FileAccess.open(path, FileAccess.WRITE)
	file.store_string("#TITLE SIGNAL\n#ARTIST YOKKO Neko\n#BPM 150\n#WAV01 quiet.wav\n#BMP01 sky.png\n#BACKBMP sky.png\n#00004:01\n")
	if dual:
		file.store_line("#PLAYER 3")
	# Sixteenths at 150 BPM. Tap, hold and both white and blue key types.
	var pattern := {
		16: [0, 6, 12, 16, 22, 28], 11: [1, 5, 9, 13, 18, 23, 27],
		12: [2, 7, 11, 20, 26, 30], 13: [3, 8, 15, 21, 24, 29],
		14: [4, 9, 13, 17, 22, 28], 15: [2, 7, 12, 16, 21, 27],
		18: [1, 4, 10, 14, 19, 25, 31], 19: [0, 5, 8, 15, 23, 30],
		52: [14, 18], 59: [10, 13],
	}
	for measure in 2:
		for channel: int in pattern:
			var row := ""
			for i in 16:
				row += "01" if 16 * measure + i in pattern[channel] else "00"
			file.store_line("#%03d%02d:" % [measure, channel] + row)
			if dual:
				file.store_line("#%03d%02d:" % [measure, channel + 10] + row)
	file.store_line("#00811:01")
	file.close()
	return path

func _ready_for(target: String) -> bool:
	while Time.get_ticks_msec() < deadline and page._state != "error":
		if page._state == target:
			if target != "select" or not page.get_node("Select")._busy():
				return true
		await process_frame
	printerr("Expected ", target, ", got ", page._state)
	return false

func _capture(index: int, theme: String) -> bool:
	var select := page.get_node("Select")
	if not await DeckChoice.apply(page, index, theme, deadline):
		return false
	page.notification(Node.NOTIFICATION_APPLICATION_FOCUS_IN)
	page._begin(select._chart.index, select._chart)
	if not await _ready_for("playing"):
		return false
	var model := page.get_node("Round")
	var controls := page.get_node("ReplayControls")
	var mini := controls.get_node("%Mini") as Control
	if mini.get_rect().intersects(page.get_node("Field").HudBounds("PlayArea")):
		printerr("Autoplay covers the stage")
		return false
	# The same hide-controls shortcut as a player taking a screenshot.
	var key := InputEventKey.new()
	key.physical_keycode = KEY_H
	key.ctrl_pressed = true
	key.pressed = true
	controls.handle(key, page.shortcuts)
	while page._state == "playing" and model.Position().at < 1210 and Time.get_ticks_msec() < deadline:
		await process_frame
	if page._state != "playing" or not page.get_node("Movie").visible:
		return false
	var at: float = model.Position().at
	await RenderingServer.frame_post_draw
	var shot := root.get_texture().get_image()
	var field := page.get_node("Field")
	var lanes: Rect2 = field.HudBounds("PlayArea")
	print(theme, " / ", model.LayoutName(), " / ", at, " ms / ", lanes)
	var expected := "14K+2S" if dual else "7K+1S"
	if shot.get_size() != Vector2i(2560, 1440) or model.LayoutName() != expected or at > 1290:
		return false
	if theme == "aerial":
		var matte: ColorRect = page.get_node("BgaBackdrop")
		var movie: TextureRect = page.get_node("Movie")
		var rail: Rect2 = field.HudBounds("HitError")
		print("aerial timing ", rail, " / BGA ", matte.get_rect())
		if not lanes.encloses(rail) or absf(rail.get_center().x - lanes.get_center().x) > 1 \
				or rail.intersects(field.HudBounds("Health")) or rail.intersects(field.HudBounds("Progress").grow(15)):
			printerr("Timing bar must clear both gauges and stay centred inside the deck")
			return false
		if not matte.visible or not matte.get_rect().is_equal_approx(Rect2(movie.position, movie.size * movie.scale)) \
				or not is_equal_approx(matte.size.aspect(), movie.texture.get_size().aspect()) or lanes.intersects(matte.get_rect()):
			printerr("BGA backdrop does not follow the original picture")
			return false
	if shot.save_png(out.path_join(theme + ".png")) != OK:
		return false
	deadline = Time.get_ticks_msec() + 3500
	model.Leave()
	return await _ready_for("select")

func _run() -> void:
	out = OS.get_environment("NEKO_DECK_CAPTURES")
	if out.is_empty() or not OS.has_environment("NEKO_ISOLATED_ROUND"):
		printerr("Isolate APPDATA and set NEKO_ISOLATED_ROUND and NEKO_DECK_CAPTURES")
		quit(1)
		return
	DirAccess.make_dir_recursive_absolute(out)
	root.mode = Window.MODE_WINDOWED
	root.size = Vector2i(2560, 1440)
	var path := _fixture()
	var app := load("res://app/windows.tscn").instantiate() as Node
	root.add_child(app)
	if not app.has_node("Play/Mods/Model"):
		printerr("Cannot capture a round without the gameplay mod selector")
		quit(1)
		return
	app.get_node("Home")._level(0.0, true, false)
	var panel := app.get_node("Skins")
	panel.open()
	await panel.library.Finished
	panel.get_node("%Bms").pressed.emit()
	await panel.library.Finished
	if panel.browser.active.info.name != "ORBIT" or panel.list.item_count != 4 or panel.get_node("%Remove").visible:
		printerr("BMS skin library unavailable")
		quit(1)
		return
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(out.path_join("picker.png"))
	panel._close()
	await app._enter_play(path)
	page = app.get_node("Play")
	deadline = Time.get_ticks_msec() + 12000
	if not await _ready_for("select") or page.get_node("Select")._chart.is_empty():
		quit(1)
		return
	page.visuals.set_gameplay(true, 15)
	var mods := page.get_node("Mods/Model")
	mods.ResetMods()
	mods.ToggleMod("autoplay")
	page.get_node("Judgement").model.SelectStyle("Bms7")
	var themes := ["ORBIT", "aerial", "GenericTheme"]
	var only := OS.get_environment("NEKO_DECK_THEME")
	if not only.is_empty() and only not in themes:
		quit(1)
		return
	for i in themes.size():
		if not only.is_empty() and only != themes[i]:
			continue
		deadline = Time.get_ticks_msec() + 6200
		if not await _capture(i + 1, themes[i]):
			printerr("BMS capture failed for ", themes[i], " / ", page._state)
			quit(1)
			return
	quit(0)
