extends ColorRect

signal closed(browse: bool, identity: String)
const Style := preload("res://pages/downloads/style.gd")
const PageTurn := preload("res://components/transitions/page_turn.gd")
var _connected := false
var _motion := true
var _identity := ""
var _mirror_source: Node

func _ready() -> void:
	theme = Style.browser(theme)
	$Body/Navigation/Gap.item_rect_changed.connect(_fit_transfer)
	$Body.visibility_changed.connect(_fit_transfer)
	%Filters.resized.connect(_fit_backdrop)
	_fit_backdrop()
	%Games.chosen.connect(_source)
	%Browse.configure({"OsuMania": "download.sets", "OsuPacks": "download.packs"}, 90)
	%Browse.chosen.connect(_source)
	%Close.pressed.connect(_close.bind(false))
	%Library.pressed.connect(_close.bind(true))
	%Filters.edited.connect(_search)
	%Catalog.switched.connect(_detected)
	%Catalog.reset_requested.connect(%Filters.reset_filters)
	%Catalog.edit_requested.connect(%Filters.focus_query)
	%Catalog.page_turning.connect(%Transfer.clear_notice)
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
	%Transfer.jobs_changed.connect(_jobs_changed)
	%Transfer.queue_toggled.connect(func(opened: bool) -> void: $Dock/Scrim.visible = opened)
	%Transfer.saved.connect(_saved)
	for detail in [%Details, %Song]:
		detail.cover_view_changed.connect(func(opened: bool) -> void: $Dock.visible = not opened)
	for view in [%Catalog, %Details, %Song]:
		view.mirror_picker.chosen.connect(_choose_mirror)
	bind_mirrors(null)
	set_process_input(false)
	if visible:
		open(false)

func bind(model: Node) -> void:
	_connected = true
	%Catalog.bind(model)
	if visible:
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
	preload("res://components/motion/preference.gd").apply(self, motion)
	_motion = motion
	_identity = ""
	if _connected:
		%Transfer.bind(_mirror_source)
	_library_action("download.library")
	_show_source(%Games.game)
	show()
	set_process_input(true)
	PageTurn.forward(self, motion)
	%Filters.set_motion(motion)
	%Transfer.motion = motion
	%Library.motion = motion
	%Catalog.set_motion(motion)
	%Close.motion = motion
	%Filters.select_source(%Games.game)
	if not OS.has_feature("mobile"):
		%Filters.focus_query()

func _source(game: String) -> void:
	if game == %Games.game:
		%Browse.present(game, false)
		return
	PageTurn.dissolve(self, _motion)
	_show_source(game)
	%Transfer.clear_notice()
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
	%Transfer.clear_notice()
	%Catalog.query(%Games.game, keyword, problem, delay, %Filters.has_filters())

func _details(index: int, data: Dictionary, texture: Texture2D) -> void:
	if not %Details.visible:
		PageTurn.forward(self, _motion)
		%Transfer.clear_notice()
		_lock(true)
		$Body.hide()
	%Details.open(index, data, texture, _motion, %Catalog.neighbours())
	%Details.show_jobs(%Transfer.states())

func _fit_backdrop() -> void:
	var height: float = $Body/Content.position.y + %Filters.size.y
	$Body/Backdrop.offset_bottom = height
	%HeaderWash.offset_bottom = height
	%HeaderWash.material.set_shader_parameter("extent", Vector2(size.x, height))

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
	if not %Song.visible:
		PageTurn.section(self, _motion, true)
	%Details.hide()
	%Song.open(index, data, data.get("art"), _motion)
	%Song.show_jobs(%Transfer.states())
	%Song.present_pack_link(context)

func _browse_song(position: int) -> void:
	%Song.set_loading(true)
	%Details.move_track(position)

func _return_to_pack(_index: int) -> void:
	PageTurn.section(self, _motion, false)
	%Details.restore_pack()

func _return_to_list(index: int) -> void:
	PageTurn.back(self, _motion)
	$Body.show()
	_lock(false)
	%Catalog.focus_card(index)

func _install(index: int, difficulty := -1) -> void:
	%Transfer.install(index, difficulty)

func _fit_transfer() -> void:
	# Long translated titles can extend past the centered dock in the list.
	var available: Rect2 = $Body/Navigation/Gap.get_global_rect() if $Body.visible else get_global_rect()
	var center := get_global_rect().get_center().x
	var width := minf(506.0, available.size.x)
	var x := clampf(center - width * 0.5, available.position.x, available.end.x - width)
	%Transfer.offset_left = x - center
	%Transfer.offset_right = %Transfer.offset_left + width

func _jobs_changed(states: Dictionary) -> void:
	%Catalog.show_jobs(states)
	for detail in [%Details, %Song]:
		detail.show_jobs(states)
	%Library.disabled = %Transfer.active() or %Details.visible or %Song.visible

func _lock(busy: bool) -> void:
	%Browse.present(%Games.game, busy)
	for button in [%Games, %Close]:
		button.disabled = busy
	%Library.disabled = busy or %Transfer.active()
	%Catalog.lock(busy)
	%Filters.lock(busy)

func _saved(key: String, identity: String, visit_library: bool) -> void:
	_identity = identity
	_library_action("download.select")
	%Catalog.saved(key, %Filters.hiding_installed())
	for detail in [%Details, %Song]:
		detail.saved(key)
	if %Details.index >= 0 and %Filters.hiding_installed():
		%Details.refresh_neighbours(%Catalog.neighbours(%Details.index))
	if visit_library:
		_close.call_deferred(true)

func _library_action(key: String) -> void:
	%Library.set_caption(key)
	%Library.accessibility_name = key

func _close(browse: bool) -> void:
	if %Transfer.active():
		%Transfer.show_queue()
		return
	%Song.dismiss()
	%Details.dismiss()
	set_process_input(false)
	PageTurn.back(self, _motion)
	hide()
	%Catalog.clear()
	%Filters.clear()
	%Transfer.clear()
	if _connected:
		%Transfer.unbind()
	closed.emit(_connected and (browse or not _identity.is_empty()), _identity)

func _input(event: InputEvent) -> void:
	var detail := %Song if %Song.visible else %Details
	if %Transfer.queue_visible() or %Games.get_popup().visible or %Filters.rules_visible() or \
			%Catalog.mirror_picker.get_popup().visible or detail.mirror_picker.get_popup().visible:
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
			%Transfer.escape()
		elif not %Filters.collapse():
			_close(false)
	elif detail.visible and not event.is_alt_pressed() and event.keycode in [KEY_LEFT, KEY_RIGHT]:
		if not detail.step(-1 if event.keycode == KEY_LEFT else 1):
			return
	elif detail.visible:
		return
	elif event.is_alt_pressed() and event.keycode in [KEY_LEFT, KEY_RIGHT]:
		%Catalog.turn(-1 if event.keycode == KEY_LEFT else 1)
	elif event.keycode == KEY_F and event.is_command_or_control_pressed():
		%Filters.focus_query()
	else:
		return
	get_viewport().set_input_as_handled()
