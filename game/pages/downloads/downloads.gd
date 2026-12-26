extends ColorRect

signal closed(browse: bool, identity: String)
const Style := preload("res://pages/downloads/style.gd")
var _connected := false
var _motion := true
var _identity := ""
var _animation: Tween
var _mirror_source: Node

func _ready() -> void:
	theme = Style.browser(theme)
	%Filters.attach(%Query)
	%Search.pressed.connect(%Filters.submit)
	%Games.chosen.connect(_source)
	%Browse.configure({"OsuMania": "download.sets", "OsuPacks": "download.packs"}, 90)
	%Browse.chosen.connect(_source)
	%Close.pressed.connect(_close.bind(false))
	%Library.pressed.connect(_close.bind(true))
	%Filters.edited.connect(_search)
	%Catalog.switched.connect(_detected)
	%Catalog.page_turning.connect(%Transfer.clear)
	%Catalog.inspect.connect(_details)
	%Catalog.art_changed.connect(_art_changed)
	%Catalog.header_changed.connect(_header)
	%Catalog.download.connect(_install)
	%Catalog.visit.connect(%Transfer.visit)
	%Details.closed.connect(_return_to_list)
	%Details.requested.connect(_install)
	%Details.source_requested.connect(%Transfer.visit)
	%Details.track_opened.connect(_song)
	%Details.track_failed.connect(%Song.dismiss)
	%Details.browse.connect(%Catalog.inspect_neighbour)
	%Song.browse.connect(_browse_song)
	%Song.closed.connect(_return_to_pack)
	%Song.requested.connect(_install)
	%Song.source_requested.connect(%Transfer.visit)
	%Transfer.busy_changed.connect(_lock)
	%Transfer.saved.connect(_saved)
	for view in [%Catalog, %Details, %Song]:
		view.mirror_picker.chosen.connect(_choose_mirror)
	bind_mirrors(null)
	set_process_input(false)
	if visible:
		open(false)

func bind(model: Node) -> void:
	_connected = true
	%Catalog.bind(model)
	%Transfer.bind(model)
	%Details.bind(model)
	bind_mirrors(model)

func bind_mirrors(model: Node) -> void:
	_mirror_source = model
	var names: PackedStringArray = model.MirrorNames() if model else PackedStringArray(preload("res://pages/downloads/sample.gd").MIRRORS)
	var selected: String = model.GetMirror() if model else ""
	for view in [%Catalog, %Details, %Song]:
		view.mirror_picker.configure(names, selected)

func _choose_mirror(name: String) -> void:
	if is_instance_valid(_mirror_source):
		_mirror_source.SetMirror(name)
		name = _mirror_source.GetMirror()
	for view in [%Catalog, %Details, %Song]:
		view.mirror_picker.present(name)

func open(motion: bool) -> void:
	_motion = motion
	_identity = ""
	_library_action("download.library")
	_show_source(%Games.game)
	show()
	set_process_input(true)
	if _animation:
		_animation.kill()
	modulate.a = 1.0
	%Search.motion = motion
	%Library.motion = motion
	%Catalog.set_motion(motion)
	if motion:
		_animation = create_tween().set_trans(Tween.TRANS_QUART).set_ease(Tween.EASE_OUT)
		_animation.tween_property(self, "modulate:a", 1.0, 0.22).from(0.0)
	%Close.motion = motion
	%Filters.select_source(%Games.game)
	if not OS.has_feature("mobile"):
		%Filters.focus_query()

func _source(game: String) -> void:
	if game == %Games.game:
		%Browse.present(game, false)
		return
	_show_source(game)
	%Transfer.clear()
	%Filters.select_source(game)
	if not OS.has_feature("mobile"):
		%Filters.focus_query()

func _show_source(game: String) -> void:
	%Games.present(game)
	%Browse.visible = game in ["OsuMania", "OsuPacks"]
	%Browse.present(game, false)

func _detected(game: String) -> void:
	_show_source(game)
	%Filters.select_source(game, false)

func _search(keyword: String, problem: String, delay: float) -> void:
	if %Transfer.visible and not %Transfer.active():
		%Transfer.clear()
	%Catalog.query(%Games.game, keyword, problem, delay)

func _details(index: int, data: Dictionary, texture: Texture2D) -> void:
	if not %Details.visible:
		%Transfer.clear()
		_lock(true)
		$Body.hide()
	%Details.open(index, data, texture, _motion, %Catalog.neighbours())

func _header(texture: Texture2D) -> void:
	%HeaderWash.texture = texture
	%HeaderWash.visible = texture != null

func _art_changed(index: int, texture: Texture2D) -> void:
	if %Details.index >= 0:
		%Details.update_thumbnail(index, texture)
	if %Song.index == index:
		%Song.set_art(texture)
	elif %Details.index == index:
		%Details.set_art(texture)

func _song(index: int, data: Dictionary, context: Dictionary) -> void:
	%Details.hide()
	%Song.open(index, data, data.get("art"), _motion)
	%Song.present_pack_link(context)

func _browse_song(position: int) -> void:
	%Song.set_loading(true)
	%Details.move_track(position)

func _return_to_pack(_index: int) -> void:
	%Details.restore_pack()

func _return_to_list(index: int) -> void:
	$Body.show()
	_lock(false)
	%Catalog.focus_card(index)

func _install(index: int, difficulty := -1) -> void:
	if %Details.visible:
		%Details.dismiss()
	%Transfer.install(index, difficulty, _motion)

func _lock(busy: bool) -> void:
	%Browse.present(%Games.game, busy)
	for button in [%Games, %Close, %Library, %Search]:
		button.disabled = busy
	%Query.visible = not %Transfer.active()
	%Catalog.lock(busy)
	%Filters.lock(busy)

func _saved(index: int, identity: String, existing: bool) -> void:
	_identity = identity
	_library_action("download.select")
	%Catalog.saved(index, %Filters.hiding_installed())
	if existing:
		_close(true)

func _library_action(key: String) -> void:
	%Library.set_caption(key)
	%Library.accessibility_name = key

func _close(browse: bool) -> void:
	if %Transfer.active():
		return
	%Song.dismiss()
	%Details.dismiss()
	set_process_input(false)
	hide()
	%Catalog.clear()
	%Filters.clear()
	%Transfer.clear()
	closed.emit(_connected and (browse or not _identity.is_empty()), _identity)

func _input(event: InputEvent) -> void:
	var detail := %Song if %Song.visible else %Details
	if %Games.get_popup().visible or %Catalog.mirror_picker.get_popup().visible or detail.mirror_picker.get_popup().visible:
		return
	if event is InputEventMouseButton and event.pressed and event.button_index == MOUSE_BUTTON_XBUTTON1 and detail.visible:
		detail.back()
		get_viewport().set_input_as_handled()
		return
	if not event is InputEventKey or not event.pressed or event.echo:
		return
	if event.keycode == KEY_ESCAPE or (detail.visible and event.is_alt_pressed() and event.keycode == KEY_LEFT):
		if detail.visible:
			detail.back()
		elif %Transfer.active():
			%Transfer.cancel()
		elif not %Filters.collapse():
			_close(false)
	elif detail.visible and not event.is_alt_pressed() and event.keycode in [KEY_LEFT, KEY_RIGHT]:
		if not detail.step(-1 if event.keycode == KEY_LEFT else 1):
			return
	elif detail.visible or %Transfer.active():
		return
	elif event.is_alt_pressed() and event.keycode in [KEY_LEFT, KEY_RIGHT]:
		%Catalog.turn(-1 if event.keycode == KEY_LEFT else 1)
	elif event.keycode == KEY_F and event.is_command_or_control_pressed():
		%Filters.focus_query()
	else:
		return
	get_viewport().set_input_as_handled()
