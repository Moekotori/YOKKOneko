extends ColorRect

signal browse(slot: int)
signal closed(index: int)
signal requested(index: int, difficulty: int)
signal source_requested(index: int)
signal track_opened(index: int, data: Dictionary, context: Dictionary)
signal track_failed
const Style := preload("res://pages/downloads/style.gd")
const Games := preload("res://pages/downloads/game_picker.gd")
var index := -1
var _choice := -1
var _website := false
var _motion := false
var _fade: Tween
var _model: Node
var _game := ""
var _cover: Texture2D
var _patterns := false
var _package := ""
@onready var mirror_picker := %Mirrors

func _ready() -> void:
	%Close.pressed.connect(back)
	%Related.browse.connect(browse.emit)
	%Related.return_to_pack.connect(back)
	%Enlarge.pressed.connect(func() -> void: $Viewer.open(_cover, _motion))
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
	_game = data.game
	%Related.present(neighbours, slot, motion)
	set_loading(false)
	%Fetch.motion = motion
	%Enlarge.motion = motion
	_motion = motion
	_choice = -1
	var pack: bool = data.game in ["OsuPacks", "Etterna"]
	var tracks: bool = not data.get("tag", "").is_empty()
	_patterns = data.game == "Bms" and data.page and data.maps.is_empty() and is_instance_valid(_model)
	_website = data.file == "" and not data.get("pending", false)
	%Heading.text = "download.pack_detail" if pack else "download.detail"
	%Game.text = Games.display_name(data.game)
	$Info.present(data)
	%Link.visible = data.page and not _website
	%Link.motion = motion
	%Close.motion = motion
	%Mirrors.visible = data.get("mirrored", false) and not data.installed
	var caption := "download.get_pack" if pack else "download.get_set"
	var icon := "download"
	if data.installed:
		caption = "download.select"
		icon = "play"
	elif _website:
		caption = "download.visit"
		icon = "external"
	%Fetch.set_caption(caption)
	%Fetch.set_icon(icon)
	%Fetch.accessibility_name = caption
	%Sleeve.present(data.title, texture, motion and switching, data.get("tag", ""))
	_backdrop(texture)
	%Balance.present({}, false)
	$Shade.material.set_shader_parameter("accent", Style.ACCENT)
	%List.follow_focus = not tracks
	%List.scroll_vertical = 0
	%Label.text = "download.tracklist" if tracks else ("download.choose" if data.maps else "download.package")
	%Count.text = str(data.maps.size()) if data.maps else ""
	_package = _information(data, tracks)
	%Status.text = _package
	%Status.visible = not %Status.text.is_empty()
	show()
	%Options.present(data.maps, data.game, motion)
	if data.maps.is_empty():
		%Fetch.grab_focus(true)
	if _patterns:
		%Label.text = "download.choose"
		%Status.text = "download.patterns_loading"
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
	$Info.modulate.a = 1.0
	$Choices.modulate.a = 1.0
	$Info.offset_left = 0
	$Info.offset_right = 0
	if not _motion:
		return
	_fade = create_tween().set_parallel().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
	if switching:
		_fade.tween_property($Choices, "modulate:a", 1.0, 0.16).from(0.3)
	else:
		_fade.tween_property(self, "modulate:a", 1.0, 0.18).from(0.0)
	_fade.tween_property($Info, "modulate:a", 1.0, 0.24).from(0.0)
	_fade.tween_property($Info, "position:x", $Info.position.x, 0.29).from($Info.position.x - 24.0)

func _information(data: Dictionary, tracks: bool) -> String:
	if tracks:
		return "download.tracks_loading"
	if data.get("oversized", false):
		return data.summary + "\n\n" + tr("download.size")
	if data.get("pending", false):
		return "download.resolve"
	if not data.maps.is_empty():
		return ""
	if data.summary:
		return data.summary
	return data.file if data.file else tr("download.source")

func _contents(slot: int, songs: Array, problem: String, maps: Array = []) -> void:
	if slot != index or not visible:
		return
	if _patterns:
		%Status.visible = maps.is_empty()
		if maps.is_empty():
			%Label.text = "download.package"
			%Status.text = _package + ("\n" + tr("download.patterns_missing") if problem else "")
		else:
			%Count.text = str(maps.size())
			%Options.present(maps, _game, _motion)
		$Choices.refresh(false)
		return
	%Tracks.present(songs)
	%Count.text = str(songs.size()) if songs else ""
	%Status.visible = songs.is_empty()
	%Status.text = "download." + problem if problem else "download.tracks_missing"
	$Choices.refresh(true)

func _pick(map: Dictionary) -> void:
	_choice = map.index
	$Info.select(map)
	%Balance.present(map, _motion)
	$Shade.material.set_shader_parameter("accent", Style.rating_color(_game, map.rating))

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
		%Status.text = "download." + problem
		%Status.show()
		track_failed.emit()
	else:
		track_opened.emit(slot, row, %Tracks.context(%Title.text))

func present_pack_link(context: Dictionary) -> void:
	%Related.present_pack(context)

func move_track(position: int) -> void:
	%Tracks.move_to(position)

func set_loading(value: bool) -> void:
	%Fetch.disabled = value
	%Link.disabled = value
	%Mirrors.disabled = value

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
	$Shade.material.set_shader_parameter("cover", texture)
	$Shade.material.set_shader_parameter("has_cover", texture != null)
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
	var slot := index
	dismiss()
	if _website:
		source_requested.emit(slot)
	else:
		requested.emit(slot, _choice)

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
