extends SceneTree
## Exercise the viewport's real hover delay and the temporary popup, without loading a library.
var _errors := 0

class RatingButton extends Button:
	func _make_custom_tooltip(_text: String) -> Object:
		var table := preload("res://pages/downloads/difficulty_tip.tscn").instantiate()
		table.present("Osu", [{"keys": 4, "name": "Normal", "rating": 2.16}])
		return table

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, description: String) -> void:
	if not ok:
		_errors += 1
		push_error(description)

func _move(point: Vector2) -> void:
	var event := InputEventMouseMotion.new()
	event.position = point
	event.global_position = point
	root.push_input(event, true)

func _click(point: Vector2) -> void:
	for down in [true, false]:
		var event := InputEventMouseButton.new()
		event.position = point
		event.global_position = point
		event.button_index = MOUSE_BUTTON_LEFT
		event.pressed = down
		root.push_input(event, true)

func _card() -> Control:
	for window in root.get_embedded_subwindows():
		if window.visible and window.theme_type_variation == &"TooltipPanel":
			var layer := window.get_node_or_null("TooltipLayer") as CanvasLayer
			if layer and layer.visible:
				return layer.get_node("Card")
	return null

func _hover(button: Button, delay := 0.53) -> Control:
	_move(button.get_global_rect().get_center())
	await create_timer(delay).timeout
	var card := _card()
	_check(card != null, "No tooltip on " + button.tooltip_text)
	if card:
		_check(root.get_visible_rect().encloses(card.get_rect()), "Tooltip stays inside the viewport")
		_check(not card.get_rect().intersects(button.get_global_rect()), "Tooltip clears the hovered button")
		_check(card.get_mouse_filter_with_override() == Control.MOUSE_FILTER_IGNORE, "Tooltip cannot take the mouse")
	return card

func _run() -> void:
	var action := Button.new()
	var table := RatingButton.new()
	for button: Button in [action, table]:
		root.add_child(button)
		button.size = Vector2(100, 60)
	var edge := root.get_visible_rect().size
	action.position = Vector2(edge.x - 100, 0)
	table.position = Vector2(0, edge.y - 60)
	action.tooltip_text = "select.start"
	table.tooltip_text = "download.difficulties"
	_move(action.get_global_rect().get_center())
	await create_timer(0.12).timeout
	_check(not _card(), "No popup while crossing a button")
	_move(edge * 0.5)
	await create_timer(0.38).timeout
	_check(not _card(), "Leaving cancels a pending tooltip")
	for locale in ["zh_CN", "en", "ja", "ko"]:
		TranslationServer.set_locale(locale)
		var card := await _hover(action)
		if card:
			var rows := card.get_node("Content/Actions")
			_check(rows.get_child_count() == 4, "Two localized launch actions " + locale)
			if rows.get_child_count() == 4:
				_check(rows.get_child(1).get_child(0).text == "Enter", "Visible Enter key " + locale)
		_move(edge * 0.5)
		await process_frame
		_check(not _card(), "No stale popup " + locale)

	preload("res://components/motion/preference.gd").apply(root, false)
	action.toggle_mode = true
	action.tooltip_text = action.tr("select.shuffle") % ["F8", "F8"]
	var shuffle := await _hover(action, 0.37)
	if shuffle:
		_check(shuffle.modulate.a == 1.0, "Motion off keeps text opaque from the start")
		var rows := shuffle.get_node("Content/Actions")
		_check(rows.visible and rows.get_child_count() == 4 and rows.get_child(3).get_child_count() == 3
			and rows.get_child(3).get_child(2).text == "Shift+F8", "Show the user's current binding")
	_click(action.get_global_rect().get_center())
	await process_frame
	_check(action.button_pressed and not _card(), "The first click activates the button and dismisses the hint")
	_move(edge * 0.5)
	action.tooltip_text = "C:/" + "unbroken-path".repeat(15)
	var long_card := await _hover(action)
	if long_card:
		_check(long_card.size.x < 480 and long_card.size.y > 80, "Wrap paths with no spaces")
	var rating := await _hover(table)
	if rating:
		_check(rating.get_node("Difficulties/Rows").get_child_count() == 3, "Retain the download table")
	table.hide()
	await process_frame
	_check(not _card(), "Hiding the owner clears the tooltip")
	action.tooltip_text = "HD\n" + action.tr("select.clear_mods")
	var mods := await _hover(action)
	if mods:
		var content := mods.get_node("Content")
		_check(content.get_child(0).text == "HD" and content.get_node("Actions").visible,
			"Keep the active mods above the reset shortcuts")
	await _check_list()
	var player := preload("res://pages/home/player.tscn").instantiate()
	root.add_child(player)
	var rail: Control = player.get_node("Seek")
	var cue: Control = rail.get_node("Cue")
	_move(rail.get_global_rect().get_center())
	await process_frame
	_check(cue.visible and cue.get_node("Body/Readout/Time").text.begins_with("0:15 / "), "Preview the pointed time")
	await create_timer(0.42).timeout
	_check(not _card(), "No duplicate popup over a waveform")
	_move(edge * 0.5)
	_check(not cue.visible, "Hide the timestamp on exit")
	player.free()
	table.free()
	action.free()
	print("tooltips: %d errors" % _errors)
	quit(1 if _errors else 0)

func _check_list() -> void:
	var scroll := ScrollContainer.new()
	scroll.size = Vector2(620, 240)
	var tracks := preload("res://pages/downloads/pack_tracks.gd").new()
	tracks.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	scroll.add_child(tracks)
	root.add_child(scroll)
	tracks.present([{"title": "A", "artist": "One"}, {"title": "B", "artist": "Two"},
		{"title": "C", "artist": "Three"}])
	await process_frame
	_move(Vector2(100, 15))
	await create_timer(0.4).timeout
	var first := _card()
	_check(first != null and first.position.x >= tracks.size.x and first.position.y < 30,
		"Anchor beside the first visible row, clear of the list")
	_move(Vector2(100, 155))
	await create_timer(0.4).timeout
	var last := _card()
	_check(last != null and last.position.y > 100 and last.get_node("Content/Title").text == "C",
		"Moving down a drawn list changes both the content and the anchor")
	scroll.free()
