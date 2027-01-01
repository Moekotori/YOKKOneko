extends SceneTree
## Sample live transitions at interruptions, without opening a library or audio device.
var _errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, label: String) -> void:
	if not ok:
		_errors += 1
		push_error(label)

func _run() -> void:
	root.size = Vector2i(2560, 1440)
	var home := load("res://pages/home/home.tscn").instantiate() as Control
	root.add_child(home)
	home._set_motion(true, false)
	home.replay()
	var logo := home.get_node("Menu/Logo")
	var row := home.get_node("Menu/Play")
	for frame in 6:
		await process_frame
	var opacity: float = row.modulate.a
	logo._toggle()
	_check(row.modulate.a == opacity, "Collapse starts from the visible menu")
	for frame in 4:
		await process_frame
	var y: float = logo.position.y
	logo.expand()
	_check(y > 0 and logo.position.y == y, "Logo keeps its pose on reversal")
	home._set_motion(false, false)
	_check(row.visible and row.modulate.a == 1.0 and logo.position.y == 0, "Instant menu reset")
	home.free()

	var demo := preload("res://dev/song_select_preview.tscn").instantiate()
	root.add_child(demo)
	var page := demo.get_node("Select")
	var bars: Control = page.bars
	var art: Node = page.artwork
	var cover: TextureRect = art.cover
	for frame in 30:
		await process_frame
	page._difficulty(2)
	for frame in 3:
		await process_frame
	var marker: Vector2 = page.carousel._marked.marker_center()
	page._difficulty(0)
	_check(marker.is_equal_approx(page.carousel._marked.marker_center()), "Arrow continues from its visible tip")
	var initial := cover.texture
	var initial_index: int = page._chart.index
	var info: Control = page.info.get_node("Info")
	var levels: Control = page.carousel.get_node("Rows")
	_check(info.position.x == 0.0, "Changing difficulty keeps the song title in place")
	page._song(1)
	for frame in 4:
		await process_frame
	_check(info.position.x < 0.0 and info.modulate.a < 1.0, "The new song slides in")
	_check(levels.get_child(0).modulate.a > levels.get_child(1).modulate.a and
			levels.get_child(0).modulate.a < 1.0, "Switching songs unfolds the difficulties in order")
	var entry_x := info.position.x
	var outgoing: float = cover.previous.modulate.a
	_check(cover.resolved_for(initial_index) == null and cover.resolved_for(page._chart.index) == cover.texture,
		"Only the active difficulty can reuse the incoming cover")
	page._song(-1)
	_check(is_equal_approx(info.position.x, entry_x), "Rapid selection keeps the reveal in motion")
	_check(outgoing > 0.0 and outgoing < 1.0 and cover.texture == initial and
			is_equal_approx(cover.previous.modulate.a, 1.0 - outgoing), "Cover reversal preserves the blend")
	page._view()
	for frame in 6:
		await process_frame
	var shade: float = art.tint.modulate.a
	page._view()
	_check(shade < 1.0 and shade == art.tint.modulate.a, "Artwork returns without a jump")
	bars.enter()
	bars.filters(3, 7, 0)
	for frame in 3:
		await process_frame
	page.configure({"gain": 0.0, "muted": true, "motion": false})
	_check(art.surface.visible and art.surface.modulate.a == 1.0 and cover.previous.texture == null and
			art.tint.modulate.a == 1.0 and not art.glints.emitting, "Artwork stops immediately")
	_check(bars.modulate.a == 1.0 and bars.get_node("Header").position.y == 0 and
			bars.search.key_button.selected == 7, "Bars settle on the last filter")
	page._mods()
	var mods := demo.get_node("Mods")
	_check(mods.visible and mods.modulate.a == 1.0 and not mods._buttons["double-time"].motion,
			"Mods follow the current motion setting")
	cover.request(101, null, initial, true, 0.5)
	_check(cover.resolved_for(101) == null, "Pending artwork cannot reuse the last chart")
	cover.loaded(101, null)
	_check(cover.current() == initial and cover.resolved_for(101) == null, "The menu fallback is not a chart cover")
	mods._close()
	page._skins()
	var picker := demo.get_node("SkinPicker")
	_check(picker.visible and picker.modulate.a == 1.0 and picker.get_node("Panel").scale == Vector2.ONE,
			"The chart skin picker respects disabled motion")
	picker.close()
	page.configure({"gain": 0.0, "muted": true, "motion": true})
	page._mods()
	await process_frame
	_check(mods.modulate.a < 1.0, "The dialog starts with a soft reveal")
	mods._close()
	_check(not mods.visible and mods.modulate.a == 1.0 and mods.get_node("Body").scale == Vector2.ONE
			and page.can_process(), "Closing mid-reveal restores both the dialog and selection input")
	page._listed(0, 0, 0)
	var hint: Control = page.carousel.get_node("Empty")
	var reset: Control = page.carousel.get_node("Reset")
	_check(hint.visible and reset.visible, "An empty result offers to reset the filters")
	page.carousel.clear()
	_check(not hint.visible and not reset.visible, "A pending query never flashes the empty result")
	var field := Control.new()
	demo.add_child(field)
	var entry := preload("res://pages/play/chart_entry.gd").new(page, field)
	page.suspend()
	entry.start()
	entry.change("loading", true)
	entry.change("loading", true)
	for frame in 8:
		await process_frame
	_check(page.visible and not page.can_process() and page.scale.x > 1.0
			and art.surface.scale.x > page.scale.x and art.surface.modulate.a < page.modulate.a,
			"Both loading stages keep the moving menu behind the incoming field")
	entry.change("playing", true)
	_check(page.visible and field.z_index == 1 and field.modulate.a > 0.0 and field.modulate.a < 1.0,
			"The field starts immediately above the departing picker")
	for frame in 16:
		await process_frame
	_check(not page.visible and field.z_index == 0 and field.modulate.a == 1.0 and page.modulate.a == 1.0
			and page.scale == Vector2.ONE and art.surface.scale == Vector2.ONE
			and art.surface.modulate.a == 1.0 and page.mouse_behavior_recursive == Control.MOUSE_BEHAVIOR_INHERITED,
			"Launch releases the selection at its original pose")
	page.show()
	entry.start()
	await process_frame
	page.configure({"gain": 0.0, "muted": true, "motion": false})
	entry.change("playing", false)
	_check(not page.visible and page.scale == Vector2.ONE and field.modulate.a == 1.0,
			"Disabling motion interrupts an active launch")
	entry.change("loading", true)
	entry.change("playing", true)
	_check(field.modulate.a == 1.0, "A retry skips the launch")
	demo.free()

	var fixture := preload("res://dev/pause_preview.tscn").instantiate()
	root.add_child(fixture)
	var menu := fixture.get_node("PauseMenu")
	var sequence := menu.get_node("Entrance")
	var primary := menu.get_node("%Continue")
	var rect: Rect2 = primary.get_global_rect()
	sequence.advance(0.075)
	_check(primary.reveal < 1.0 and primary.reveal > menu.get_node("%Return").reveal and primary.get_global_rect() == rect,
			"Pause actions lead with Continue without moving its hit region")
	menu.dismiss()
	_check(not sequence.is_playing() and primary.reveal == 1.0, "Dismiss stops the pause animation")
	fixture.free()
	var play := load("res://pages/play/play.tscn").instantiate() as Control
	root.add_child(play)
	var overlay := play.get_node("Overlay")
	var reveal := overlay.get_node("Entrance")
	var score := overlay.get_node("Card/Score")
	overlay.show()
	score.text = "0986510"
	reveal.reveal(true)
	reveal.advance(0.08)
	_check(score.scale.x < 1.0 and score.text == "0986510", "Result animation preserves the score")
	overlay.hide()
	_check(not reveal.is_playing() and score.scale == Vector2.ONE, "Results stop on hide")
	reveal.reveal(false)
	_check(not reveal.is_playing() and overlay.modulate.a == 1.0, "Instant results")
	play.free()
	await process_frame
	print("Transition checks: ", _errors, " errors")
	quit(int(_errors != 0))
