extends ColorRect

signal browse(slot: int)
signal closed(index: int)
signal requested(index: int, difficulty: int)
signal source_requested(index: int)
signal track_opened(index: int, data: Dictionary, context: Dictionary)
signal track_failed
signal cover_view_changed(opened: bool)
const Games := preload("res://pages/downloads/game_picker.gd")
const Style := preload("res://pages/downloads/style.gd")
var index := -1
var _choice := -1
var _website := false
var _browser := false
var _motion := false
var _fade: Tween
var _model: Node
var _game := ""
var _cover: Texture2D
var _patterns := false
var _package: Dictionary
var _key := ""
var _installed := false
var _loading := false
var _mirrored := false
var _caption := ""
var _jobs: Dictionary = {}
@onready var mirror_picker := %Mirrors

func _ready() -> void:
	%Close.pressed.connect(back)
	%Related.browse.connect(browse.emit)
	%Related.return_to_pack.connect(back)
	%Enlarge.pressed.connect(func() -> void: $Viewer.open(_cover, _motion))
	$Viewer.visibility_changed.connect(func() -> void: cover_view_changed.emit($Viewer.is_visible_in_tree()))
	%Link.pressed.connect(func() -> void: source_requested.emit(index))
	%Options.chosen.connect(_pick)
	%Tracks.chosen.connect(_track)
	%Fetch.pressed.connect(_fetch)

func bind(model: Node) -> void:
	if is_instance_valid(_model):
		_model.ClearContents()
		_model.ContentsReady.disconnect(_contents)
		_model.PackArtReady.disconnect(_pack_art)
		_model.TrackReady.disconnect(_track_ready)
	_model = model
	if _model:
		_model.ContentsReady.connect(_contents)
		_model.PackArtReady.connect(_pack_art)
		_model.TrackReady.connect(_track_ready)

func _exit_tree() -> void:
	bind(null)

func open(slot: int, data: Dictionary, texture: Texture2D, motion: bool, neighbours: Array[Dictionary] = []) -> void:
	var switching := visible
	if switching:
		_release(true)
	index = slot
	_key = data.key
	_installed = data.installed
	_game = data.game
	%Related.present(neighbours, slot, motion)
	_layout_footer()
	_loading = false
	%Fetch.motion = motion
	%Enlarge.motion = motion
	_motion = motion
	_choice = -1
	var pack: bool = data.game in ["OsuPacks", "Etterna", "StepMania"]
	var tracks: bool = not data.get("tag", "").is_empty()
	_patterns = data.game == "Bms" and data.page and data.maps.is_empty() and is_instance_valid(_model)
	_browser = data.get("browser", false)
	_website = data.file == "" and not _installed and not _browser and not data.get("pending", false)
	%Heading.text = "download.pack_detail" if pack else "download.detail"
	%Game.text = Games.display_name(data.game)
	%Rank.present(data.get("status", ""))
	%Info.present(data)
	%Link.visible = data.page and not _website
	%Link.motion = motion
	%Close.motion = motion
	_mirrored = data.get("mirrored", false)
	_caption = "download.get_pack" if pack else "download.get_set"
	_update_action()
	%Sleeve.present(data.title, texture, motion and switching, data.get("tag", ""))
	_backdrop(texture)
	%Stats.present({})
	%Balance.present({}, false)
	%List.follow_focus = not tracks
	%List.scroll_vertical = 0
	%Label.text = "download.tracklist" if tracks else ("download.difficulties" if data.maps else "download.package")
	%Count.text = str(data.maps.size()) if data.maps else ""
	_package = data
	_information(tracks)
	%Status.visible = not %Status.text.is_empty()
	show()
	%Options.present(data.maps, data.game, motion)
	if data.maps.is_empty():
		%Fetch.grab_focus(true)
	if _patterns:
		%Label.text = "download.difficulties"
		%Status.display("download.patterns_loading")
		%Status.show()
		_model.LoadContents(index)
	elif tracks:
		if is_instance_valid(_model):
			_model.LoadContents(index)
		else:
			_contents(index, data.get("tracks", []), "")
	$Choices.refresh(tracks)
	_entrance(switching)

func _entrance(switching: bool) -> void:
	modulate.a = 1.0
	%Info.modulate.a = 1.0
	$Choices.modulate.a = 1.0
	%Info.offset_left = 0
	%Info.offset_right = 0
	if not _motion:
		return
	_fade = create_tween().set_parallel().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
	if switching:
		_fade.tween_property($Choices, "modulate:a", 1.0, 0.16).from(0.3)
	else:
		_fade.tween_property(self, "modulate:a", 1.0, 0.18).from(0.0)
	_fade.tween_property(%Info, "modulate:a", 1.0, 0.24).from(0.0)
	_fade.tween_property(%Info, "position:x", %Info.position.x, 0.29).from(%Info.position.x - 24.0)

func _information(tracks: bool, missing := false) -> void:
	if tracks:
		%Status.display("download.tracks_loading")
	elif _package.get("oversized", false):
		%Status.display("%s\n\n%s", [_package.summary, &"download.size"])
	elif _browser and not _installed:
		%Status.display("download.browser_note")
	elif _package.get("pending", false):
		%Status.display("download.resolve")
	elif not _package.maps.is_empty():
		%Status.display("")
	else:
		var source: String = _package.summary if _package.summary else _package.file
		if missing:
			%Status.display("%s\n%s", [source if source else &"download.source", &"download.patterns_missing"])
		else:
			%Status.display(source if source else "download.source")

func _contents(slot: int, songs: Array, problem: String, maps: Array = [], via_browser := false) -> void:
	if slot != index or not visible:
		return
	if _patterns:
		if via_browser:
			_browser = true
			_website = false
			%Link.show()
			_update_action()
			_information(false)
		%Status.visible = maps.is_empty() or (_browser and not _installed)
		if maps.is_empty():
			%Label.text = "download.package"
			_information(false, not problem.is_empty())
		else:
			%Count.text = str(maps.size())
			%Options.present(maps, _game, _motion)
		$Choices.refresh(false)
		return
	%Tracks.present(songs)
	%Count.text = str(songs.size()) if songs else ""
	%Status.visible = songs.is_empty()
	%Status.display(Style.problem_key(problem) if problem else "download.tracks_missing")
	$Choices.refresh(true)

func _pick(map: Dictionary) -> void:
	_choice = map.index
	%Selection.text = "%dK    %s" % [map.keys, Style.difficulty_name(map)]
	%Selection.add_theme_color_override("font_color", Style.rating_color(_game, map.rating, map.keys))
	%Stats.present(map)
	%Balance.present(map, _motion)
	$Choices.align_summary()

func _pack_art(slot: int, part: int, texture: Texture2D) -> void:
	if slot != index or not visible:
		return
	%PackArt.add_cover(part, texture)
	if part == 0:
		_backdrop(texture)

func _track(position: int) -> void:
	%Status.hide()
	if is_instance_valid(_model):
		%Tracks.loading(position)
		_model.OpenTrack(index, position)
	else:
		var row := preload("res://pages/downloads/sample.gd").song(position)
		_track_ready(32, row, "")

func _track_ready(slot: int, row: Dictionary, problem: String) -> void:
	if index < 0 or not %Tracks.visible:
		return
	%Tracks.loading(-1)
	if problem:
		%Status.display(Style.problem_key(problem))
		%Status.show()
		track_failed.emit()
	else:
		track_opened.emit(slot, row, %Tracks.context(%Title.text))

func present_pack_link(context: Dictionary) -> void:
	%Related.present_pack(context)
	_layout_footer()

func refresh_neighbours(entries: Array[Dictionary]) -> void:
	%Related.present(entries, index, _motion)
	_layout_footer()

func _layout_footer() -> void:
	$Footer.visible = %Related.visible
	$Choices.reserve_footer($Footer.size.y if $Footer.visible else 0.0)

func move_track(position: int) -> void:
	%Tracks.move_to(position)

func set_loading(value: bool) -> void:
	_loading = value
	_update_action()

func saved(key: String) -> void:
	if index >= 0 and key == _key:
		_installed = true
		_website = false
		if _browser:
			%Status.hide()
		_update_action()

func show_jobs(states: Dictionary) -> void:
	_jobs = states
	if index >= 0:
		_update_action()

func _update_action() -> void:
	var state: String = _jobs.get(_key, "")
	var caption := _caption
	var icon := "download"
	if state:
		caption = "download." + state
		icon = "clock" if state == "queued" else "download"
	elif _installed:
		caption = "download.select"
		icon = "play"
	elif _website:
		caption = "download.visit"
		icon = "external"
	elif _browser:
		caption = "download.browser"
		icon = "external"
	elif not _jobs.is_empty():
		caption = "download.enqueue"
		icon = "plus"
	%Fetch.set_caption(caption)
	%Fetch.set_icon(icon)
	%Fetch.tooltip_text = "download.browser_note" if caption == "download.browser" else ""
	%Fetch.active = state == "downloading"
	%Fetch.accessibility_name = caption
	%Fetch.disabled = _loading or not state.is_empty() or (_installed and not _jobs.is_empty())
	%Link.disabled = _loading
	%Mirrors.visible = _mirrored and not _installed
	%Mirrors.disabled = _loading or not state.is_empty()

func restore_pack() -> void:
	if is_instance_valid(_model):
		_model.ClearContents()
	show()
	%Tracks.loading(-1)
	%Tracks.grab_focus()

func set_art(texture: Texture2D) -> void:
	%Sleeve.present(%Title.text, texture, _motion)
	_backdrop(texture)

func _backdrop(texture: Texture2D) -> void:
	_cover = texture
	%Enlarge.visible = texture != null and _game != "OsuPacks"

func update_thumbnail(slot: int, texture: Texture2D) -> void:
	%Related.thumbnail(slot, texture)

func step(delta: int) -> bool:
	return not $Viewer.visible and %Related.step(delta)

func back() -> void:
	if $Viewer.visible:
		$Viewer.close()
	else:
		dismiss()

func _fetch() -> void:
	if _website:
		source_requested.emit(index)
	else:
		requested.emit(index, _choice)

func dismiss() -> void:
	if not visible:
		return
	hide()
	_release()
	%Related.clear()
	var slot := index
	index = -1
	closed.emit(slot)

func _release(switching := false) -> void:
	_package = {}
	%Info.clear()
	%Balance.present({}, false)
	if _fade:
		_fade.kill()
	if is_instance_valid(_model):
		_model.ClearContents()
	$Viewer.close()
	_backdrop(null)
	if not switching:
		%Sleeve.present("")
	%PackArt.clear()
	%Options.clear()
	%Tracks.present([])
