extends SceneTree
## Windows JPEG downsampling through the real catalog. Optionally supply a large JPEG after --.

func _initialize() -> void:
	_run.call_deferred()

func _run() -> void:
	var profile := OS.get_environment("NEKO_ISOLATED_LIBRARY").replace("\\", "/").simplify_path()
	if profile.is_empty() or not OS.get_user_data_dir().simplify_path().begins_with(profile + "/"):
		push_error("Use an isolated APPDATA")
		quit(1)
		return
	create_timer(5.0).timeout.connect(quit.bind(1))
	var folder := ProjectSettings.globalize_path("user://large_cover")
	DirAccess.make_dir_recursive_absolute(folder)
	var path := folder.path_join("bg.jpg")
	var args := OS.get_cmdline_user_args()
	if args.is_empty():
		var image := Image.create(5120, 3600, false, Image.FORMAT_RGB8)
		image.fill(Color.CORAL)
		image.save_jpg(path)
	else:
		DirAccess.copy_absolute(args[0], path)
	var sample := FileAccess.get_file_as_string("res://assets/audio/blue_signal_4k.osu")
	var chart := FileAccess.open(folder.path_join("cover.osu"), FileAccess.WRITE)
	chart.store_string(sample.replace("[HitObjects]", "[Events]\n0,0,\"bg.jpg\",0,0\n[HitObjects]"))
	chart.close()
	var catalog: Node = load("res://bridge/SongCatalog.cs").new()
	root.add_child(catalog)
	catalog.SetDemoFolder(folder)
	catalog.Scan(folder, "YOKKO Originals")
	await catalog.Scanned
	if catalog.LibrarySummary().charts != 1:
		quit(1)
		return
	catalog.KeepCovers(PackedInt32Array([0]), 0)
	var failed := false
	for full in [false, true]:
		catalog.Cover(0, full)
		var result: Array = await catalog.CoverLoaded
		var art: Texture2D = result[2]
		var size := art.get_size() if art else Vector2.ZERO
		print("Full=", full, " texture=", size)
		var limit := Vector2(2560, 1440) if full else Vector2(768, 384)
		if not art or size.x > limit.x or size.y > limit.y or catalog.Cover(0, full) != art:
			failed = true
		if args.is_empty() and size != Vector2(floor(5120 * limit.y / 3600), limit.y):
			failed = true
	catalog.Park()
	quit(1 if failed else 0)
