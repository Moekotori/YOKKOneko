extends SceneTree
## Exercise drop detection, the real PNG decoder, all three data formats and removal.

func _initialize() -> void:
	_run.call_deferred()

func _run() -> void:
	var profile := OS.get_environment("NEKO_ISOLATED_LIBRARY").replace("\\", "/").simplify_path()
	if profile.is_empty() or not ProjectSettings.globalize_path("user://").simplify_path().begins_with(profile + "/"):
		quit(1)
		return
	root.size = Vector2i(2560, 1440)
	create_timer(6).timeout.connect(func() -> void: quit(1))
	var bodies := {
		"play.lr2skin": "#INFORMATION,0,Seven,Test\n#IMAGE,light.png\n#SRC_NOTE,1,0,0,0,64,16,1,1,0\n",
		"dual.json": '{"type":2,"name":"Dual","source":[{"id":"s","path":"light.png"}],"image":[{"id":"n","src":"s","w":64,"h":16}],"note":{"note":["n"]}}',
		"pop.luaskin": 'return {type=4,name="Pop",source={{id="s",path="light.png"}},image={{id="n",src="s",w=64,h=16}},note={note={"n"}}}',
		"settings.json": '{"type":1,"note":"unrelated"}'
	}
	var items := PackedStringArray()
	for name: String in bodies:
		var path := profile.path_join(name)
		var file := FileAccess.open(path, FileAccess.WRITE)
		file.store_string(bodies[name])
		file.close()
		items.append(path)
	var image := Image.create(64, 16, false, Image.FORMAT_RGBA8)
	image.fill(Color.GOLD)
	image.save_png(profile.path_join("light.png"))
	var drop := preload("res://bridge/FileDrop.cs").new()
	root.add_child(drop)
	drop.Inspect(items)
	var result: Dictionary = await drop.Identified
	if result.skins.size() != 3 or not result.songs.is_empty():
		printerr("Expected three BMS packages ", result)
		quit(1)
		return
	var app := load("res://app/windows.tscn").instantiate() as Node
	root.add_child(app)
	app.get_node("Home")._level(0.0, true, false)
	var panel := app.get_node("Skins")
	for i in 3:
		panel.import_skin(items[i])
		var error: String = await panel.library.Finished
		await process_frame
		var expected: String = ["Seven", "Dual", "Pop"][i]
		if error or panel.browser.active.info.name != expected or not panel.get_node("%Remove").visible:
			printerr("Could not preview ", expected, " ", error)
			quit(1)
			return
		if not panel.get_node("%Bms").button_pressed or panel.list.item_count != 4 + i:
			printerr("Incorrect BMS tab or package count")
			quit(1)
			return
	panel._remove()
	await panel.library.Finished
	if panel.list.item_count != 5 or panel.get_node("%Remove").visible:
		printerr("Delete did not restore an embedded stage")
		quit(1)
		return
	panel.get_node("%Seven").pressed.emit()
	await panel.library.Finished
	if panel.list.item_count != 3 or not panel.get_node("%Seven").button_pressed:
		printerr("BMS choices leaked into 7K")
		quit(1)
		return
	print("BMS drop, preview, delete and separate 7K library passed")
	quit(0)
