extends SceneTree

func _initialize() -> void:
	_run.call_deferred()

func _run() -> void:
	var isolated := OS.get_environment("NEKO_ISOLATED_LIBRARY").replace("\\", "/").simplify_path()
	if isolated.is_empty() or not OS.get_user_data_dir().begins_with(isolated + "/"):
		push_error("Use an isolated APPDATA")
		quit(1)
		return
	var file := FileAccess.open("user://play-tuning.cfg", FileAccess.WRITE)
	file.store_string("[test]\nvalue=1\n")
	file.close()
	# Keep the app outside the tree so audio, presence and library scans stay off.
	var app := load("res://app/windows.tscn").instantiate() as Node
	app._backup_at_home()
	var problem: String = await app.get_node("Backup").Finished
	await process_frame
	app.free()
	if problem or not FileAccess.file_exists("user://backups/latest.zip"):
		push_error("Automatic backup failed: " + problem)
		quit(1)
		return
	var profile := preload("res://pages/profile/profile.tscn").instantiate()
	root.add_child(profile)
	profile.open(false)
	await profile.get_node("Model").Loaded
	var backup := profile.get_node("Backup")
	# Exercise the button without opening Explorer on the test machine.
	backup.Finished.disconnect(profile._backed_up)
	var button := profile.view.items.get_child(0).get_child(-1) as Button
	if not button or button.text != "profile.backup":
		push_error("Missing backup button")
		quit(1)
		return
	button.pressed.emit()
	problem = await backup.Finished
	profile.view.close()
	profile.queue_free()
	await process_frame
	print("Player backup scene: ", "passed" if problem.is_empty() else problem)
	quit(int(not problem.is_empty()))
