extends SceneTree
## Count actual catalog calls while interrupting the 2K preview between animation frames.

class Catalog extends "res://dev/song_select_preview.gd":
	var rows := 0
	var levels := 0
	var ratings := 0
	var thumbnails := 0
	var active := -1
	var retained := PackedInt32Array()

	func _ready() -> void:
		# Use just the offline catalog, without loading other screens or global shortcuts.
		set_process_unhandled_key_input(false)

	func Row(position: int) -> Dictionary:
		rows += 1
		return super.Row(position)

	func Level(position: int, level: int) -> Dictionary:
		levels += 1
		return super.Level(position, level)

	func RequestStars(_ids: PackedInt32Array, _pattern_count := 0) -> void:
		ratings += 1

	func Cover(index: int, full: bool) -> Texture2D:
		if not full:
			thumbnails += 1
		return super.Cover(index, full)

	func KeepCovers(ids: PackedInt32Array, index: int) -> void:
		retained = ids
		active = index

var _errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, message: String) -> void:
	if not ok:
		push_error(message)
		_errors += 1

func _run() -> void:
	root.size = Vector2i(2560, 1440)
	var demo := Catalog.new()
	root.add_child(demo)
	var page := preload("res://pages/song_select/song_select.tscn").instantiate()
	root.add_child(page)
	page.configure({"motion": false, "gain": 0.0, "muted": true})
	page.bind(demo)
	await process_frame
	page._select(3, 0)
	page.configure({"motion": true, "gain": 0.0, "muted": true})
	demo.rows = 0
	demo.levels = 0
	demo.ratings = 0
	demo.thumbnails = 0
	var costs := PackedInt64Array()
	for i in 48:
		var start := Time.get_ticks_usec()
		page._difficulty((i + 1) % 3)
		costs.append(Time.get_ticks_usec() - start)
		if i == 4:
			_check(demo.active == 32 and demo.retained.has(32) and page.carousel._active.chart == 32,
				"Changing difficulty should keep the correct cover")
		await process_frame
	costs.sort()
	print("48 difficulty changes: rows=%d levels=%d thumbnails=%d ratings=%d P95=%dus P99=%dus" %
		[demo.rows, demo.levels, demo.thumbnails, demo.ratings, costs[45], costs[47]])
	_check(demo.rows == 0 and demo.levels == 48 and demo.thumbnails <= 48 and demo.ratings == 0,
		"In-window changes should not reload adjacent songs or restart the star request")
	_check(page._chart.index == 30 and page.carousel._marked.level == 0, "Last difficulty wins")
	var cover := page.get_node("Cover")
	var rows := page.carousel.get_node("Rows") as Control
	page._song(1)
	for frame in 8:
		await process_frame
	_check(rows.size.y > 0.0 and page.info.get_node("Info").modulate.a > 0.9
			and page.info.get_node("Scores").modulate.a > 0.9, "Keep details visible while changing songs")
	var front: Texture2D = cover.texture
	var back: Texture2D = cover.previous.texture
	var alpha: float = cover.previous.modulate.a
	page._song(1)
	_check(cover.texture == front and cover.previous.texture == back and cover.previous.modulate.a == alpha,
		"A third cover should not abruptly discard either visible layer")
	_check(cover.current() == page.artwork.texture_for(page._chart, true), "Launch uses the latest artwork")
	var dimmest := 1.0
	var overlap := false
	for step in [1, 1, -1, -1, 1, -1]:
		page._song(step)
		for frame in 4:
			await process_frame
			var header: Control = page.carousel._active
			var following: Control = page.carousel._following
			if not is_equal_approx(rows.position.y, header.get_rect().end.y):
				overlap = true
			if following and rows.size.y > 0 and rows.get_rect().end.y > following.position.y:
				overlap = true
		dimmest = minf(dimmest, page.carousel._marked.modulate.a)
	_check(not overlap, "No moving song card may cross the difficulty list")
	_check(dimmest > 0.65, "Rapid selection should not leave the new difficulty invisible")
	await create_timer(0.46).timeout
	_check(page._position == 5 and cover.texture == page.artwork.texture_for(page._chart, true)
			and cover.previous.texture == null, "Background should settle on the final song")
	_check(page.carousel._active.modulate.a == 1.0 and page.carousel._marked.modulate.a == 1.0,
		"Card and rows should settle")
	_check(is_equal_approx(rows.size.y, page._group.count * rows.STEP),
		"Expected %d final rows, visible height is %.4f" % [page._group.count, rows.size.y])
	print("Rapid selection checks: ", _errors, " errors")
	quit(int(_errors != 0))
