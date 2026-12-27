extends SceneTree
## Exercise the real cover cache without a window, real music or a user profile.

const COUNT := 28
var _covers: Array[WeakRef] = []
var _shown := TextureRect.new()
var _failed := false

func _initialize() -> void:
	_run.call_deferred()

func _check(condition: bool, message: String) -> void:
	if not condition:
		push_error(message)
		_failed = true

func _live() -> int:
	var count := 0
	for item in _covers:
		if item.get_ref():
			count += 1
	return count

func _loaded(index: int, full: bool, art: Texture2D) -> void:
	_check(full == (_covers.size() >= COUNT) and art != null, "Unexpected cover")
	_covers.append(weakref(art))
	if index == 0 and not full:
		_shown.texture = art

func _run() -> void:
	var profile := OS.get_environment("NEKO_ISOLATED_LIBRARY").replace("\\", "/").simplify_path()
	if profile.is_empty() or not OS.get_user_data_dir().simplify_path().begins_with(profile + "/"):
		push_error("Use an isolated APPDATA")
		quit(1)
		return
	create_timer(4.0).timeout.connect(quit.bind(1))
	var folder := ProjectSettings.globalize_path("user://covers")
	DirAccess.make_dir_recursive_absolute(folder)
	var sample := FileAccess.get_file_as_string("res://assets/audio/blue_signal_4k.osu")
	var image := Image.create(128, 72, false, Image.FORMAT_RGB8)
	for i in COUNT:
		image.fill(Color.from_hsv(float(i) / COUNT, 0.5, 1.0))
		image.save_png(folder.path_join("%d.png" % i))
		var chart := FileAccess.open(folder.path_join("%d.osu" % i), FileAccess.WRITE)
		chart.store_string(sample.replace("Title:Blue Signal", "Title:Cover %02d" % i)
			.replace("[HitObjects]", "[Events]\n0,0,\"%d.png\",0,0\n[HitObjects]" % i))
		chart.close()
	var catalog: Node = load("res://bridge/SongCatalog.cs").new()
	root.add_child(catalog)
	root.add_child(_shown)
	catalog.SetDemoFolder(folder)
	catalog.Scan(folder, "YOKKO Originals")
	await catalog.Scanned
	if catalog.LibrarySummary().charts != COUNT:
		push_error("Incomplete test library")
		quit(1)
		return
	catalog.CoverLoaded.connect(_loaded)
	for i in COUNT:
		catalog.Cover(i, false)
		while _covers.size() <= i:
			await process_frame
	await process_frame
	print("Live textures after browsing: ", _live())
	_check(_live() == 25, "Only 24 cached thumbnails and the displayed cover should survive")
	_check(catalog.Cover(COUNT - 1, false) == _covers[-1].get_ref(), "Cache hit should reuse the same texture")
	for i in 3:
		catalog.Cover(i, true)
		while _covers.size() <= COUNT + i:
			await process_frame
	_check(_live() == 27 and not _covers[COUNT].get_ref(), "Only two full covers should stay cached")
	catalog.Park()
	await process_frame
	print("Live textures after leaving: ", _live())
	_check(_live() == 1 and _shown.texture.get_width() == 128, "Displayed cover lost or cache retained")
	_shown.texture = null
	await process_frame
	_check(_live() == 0, "Cover retained after the last view released it")
	quit(1 if _failed else 0)
