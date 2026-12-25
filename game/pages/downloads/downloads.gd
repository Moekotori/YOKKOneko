extends ColorRect

signal closed(browse: bool, identity: String)
const Row := preload("res://pages/downloads/offer.tscn")
const UI := preload("res://pages/song_select/palette.gd")
const Sample := preload("res://pages/downloads/sample.gd")
const BLUE := Color("82daf3")
const MINT := Color("77efcb")
var _model: Node
var _motion := true
var _bms := false
var _page := 0
var _offsets: Array[int] = [0]
var _next := -1
var _keyword := ""
var _drafts := ["", ""]
var _fetching := -1
var _identity := ""
var _animation: Tween
var _waiting := false

func _ready() -> void:
	%Osu.pressed.connect(_source.bind(false))
	%Bms.pressed.connect(_source.bind(true))
	%Close.pressed.connect(_close.bind(false))
	%Filters.browse.connect(_close.bind(true))
	%Filters.changed.connect(_filter)
	%Search.pressed.connect(_search)
	%Query.text_submitted.connect(func(_value: String) -> void: _search())
	%Query.text_changed.connect(func(_value: String) -> void: _edited(0.4))
	$Delay.timeout.connect(_search)
	%Prev.pressed.connect(_turn.bind(-1))
	%Next.pressed.connect(_turn.bind(1))
	%Cancel.pressed.connect(_cancel)
	%Meter.add_theme_stylebox_override("background", UI.panel(Color("343657"), 4))
	%Meter.add_theme_stylebox_override("fill", UI.panel(MINT, 4))
	%Emblem.draw.connect(_emblem)
	%Query.draw.connect(func() -> void:
		UI.icon(%Query, "search", Vector2(30, %Query.size.y * 0.5), 25, BLUE if _bms else UI.PINK))
	var local := theme.duplicate() as Theme
	local.set_stylebox("focus", "Button", UI.panel(Color.TRANSPARENT, 12, Color("f7eaffbf"), 2))
	local.set_stylebox("focus", "MenuButton", local.get_stylebox("focus", "Button"))
	for state in ["normal", "focus"]:
		var box := UI.panel(Color("1a1f39"), 12, Color("a6afdf3b" if state == "normal" else "a6afdfbd"))
		box.content_margin_left = 12
		box.content_margin_right = 12
		local.set_stylebox(state, "LineEdit", box)
		box = box.duplicate()
		box.content_margin_left = 56
		%Query.add_theme_stylebox_override(state, box)
	var track := UI.panel(Color("181c33"), 5)
	track.set_content_margin_all(5)
	local.set_stylebox("scroll", "VScrollBar", track)
	local.set_stylebox("grabber", "VScrollBar", UI.panel(Color("545d83"), 5))
	local.set_stylebox("grabber_highlight", "VScrollBar", UI.panel(Color("9da1c2"), 5))
	local.set_stylebox("grabber_pressed", "VScrollBar", UI.panel(UI.PINK, 5))
	theme = local
	for tab in [%Osu, %Bms]:
		var tint := UI.PINK if tab == %Osu else BLUE
		var active := UI.panel(Color(tint, 0.18), 14, Color(tint, 0.65))
		tab.add_theme_stylebox_override("pressed", active)
		tab.add_theme_stylebox_override("hover_pressed", active)
		tab.add_theme_stylebox_override("hover", UI.panel(Color(tint, 0.1), 14))
		for state in ["font_pressed_color", "font_hover_pressed_color", "font_hover_color"]:
			tab.add_theme_color_override(state, tint)
	set_process_input(false)
	if visible:
		open(false)

func _emblem() -> void:
	var tone := BLUE if _bms else UI.PINK
	%Emblem.draw_style_box(UI.panel(Color(tone, 0.13), 18), Rect2(Vector2(3, 3), Vector2(56, 56)))
	UI.icon(%Emblem, "download", Vector2(31, 31), 30, tone)

func bind(model: Node) -> void:
	_model = model
	_model.Results.connect(_results)
	_model.Progressed.connect(_progress)
	_model.Saved.connect(_saved)

func open(motion: bool) -> void:
	_motion = motion
	_identity = ""
	show()
	set_process_input(true)
	if _animation:
		_animation.kill()
	$Body.scale = Vector2.ONE
	modulate.a = 1.0
	for button in [%Prev, %Next, %Close]:
		button.motion = motion
	%Filters.set_motion(motion)
	if motion:
		_animation = create_tween().set_parallel().set_trans(Tween.TRANS_QUART).set_ease(Tween.EASE_OUT)
		_animation.tween_property($Body, "scale", Vector2.ONE, 0.2).from(Vector2(0.965, 0.965))
		_animation.tween_property(self, "modulate:a", 1.0, 0.16).from(0.0)
	_tabs(_bms)
	_search()
	if not OS.has_feature("mobile"):
		%Query.grab_focus()

func _source(bms: bool) -> void:
	if _fetching >= 0:
		return
	if _bms == bms:
		_tabs(bms)
		return
	_drafts[int(_bms)] = %Query.text
	%Query.text = _drafts[int(bms)]
	_tabs(bms)
	%List.hide()
	_search()

func _tabs(bms: bool) -> void:
	_bms = bms
	%Osu.set_pressed_no_signal(not bms)
	%Bms.set_pressed_no_signal(bms)
	%Query.placeholder_text = "download.bms_query" if bms else "download.osu_query"
	%Hint.text = "download.bms_hint" if bms else "download.osu_hint"
	var accent := BLUE if bms else UI.PINK
	%Search.add_theme_stylebox_override("normal", UI.panel(accent, 14))
	%Search.add_theme_stylebox_override("hover", UI.panel(accent.lightened(0.2), 14))
	%Search.add_theme_stylebox_override("pressed", UI.panel(accent.darkened(0.06), 14))
	%Emblem.queue_redraw()
	%Query.queue_redraw()

func _filter(text: String) -> void:
	if _fetching >= 0:
		return
	if text == %Query.text:
		%Filters.present(_bms, text)
		return
	%Query.text = text
	%Query.caret_column = %Query.text.length()
	_edited(0.18)

func _edited(delay: float) -> void:
	if _fetching >= 0 or not visible:
		return
	var value: Dictionary = %Filters.present(_bms, %Query.text)
	if not _model or value.problem:
		_search()
		return
	_model.ClearSearch()
	_waiting = true
	%Prev.disabled = true
	%Next.disabled = true
	%Count.text = ""
	_status("download.loading")
	_dim()
	$Delay.start(delay)

func _dim() -> void:
	if %List.visible and %List.modulate.a > 0.9:
		%List.modulate.a = 0.45
		for row in %Rows.get_children():
			row.lock(true)

func _search() -> void:
	if _fetching >= 0 or not visible:
		return
	$Delay.stop()
	_keyword = %Query.text.strip_edges()
	_offsets = [0]
	_page = 0
	var value: Dictionary = %Filters.present(_bms, _keyword)
	%ResultTitle.text = "download.results" if _keyword else "download.recent"
	if value.problem:
		if _model:
			_model.ClearSearch()
		%Number.text = tr("download.page") % 1
		_results([], -1, value.problem)
		return
	_request()

func _turn(step: int) -> void:
	if _waiting or _fetching >= 0 or (_page == 0 and step < 0) or (_next < 0 and step > 0):
		return
	if step > 0:
		_offsets.resize(_page + 1)
		_offsets.append(_next)
	_page += step
	_request()

func _request() -> void:
	_next = -1
	_waiting = true
	%Number.text = tr("download.page") % (_page + 1)
	%Prev.disabled = true
	%Next.disabled = true
	%Count.text = ""
	_dim()
	%Message.text = "download.loading"
	%Message.visible = not %List.visible
	_status("download.loading" if %List.visible else "")
	if _model:
		_model.Search(_bms, _keyword, _offsets[_page])
	else:
		_results(Sample.rows(_bms, _keyword), -1, "")
		_status("select.demo_only")

func _results(rows: Array, next: int, problem: String) -> void:
	if not visible:
		return
	_waiting = false
	_status("")
	if not rows.is_empty() and rows[0].get("bms", _bms) != _bms:
		_tabs(not _bms)
		%Filters.present(_bms, _keyword)
	_next = next
	%Prev.disabled = _page == 0
	%Next.disabled = next < 0
	%Count.text = tr("download.count") % rows.size() if not rows.is_empty() else ""
	%List.modulate.a = 1.0
	%Message.visible = rows.is_empty()
	%List.visible = not rows.is_empty()
	%Message.text = "download." + problem if problem else ("download.more" if next >= 0 else "download.empty")
	%List.scroll_vertical = 0
	for i in maxi(rows.size(), %Rows.get_child_count()):
		if i == %Rows.get_child_count():
			var entry := Row.instantiate()
			%Rows.add_child(entry)
			entry.requested.connect(_install)
			entry.source_requested.connect(_visit)
		var row := %Rows.get_child(i)
		if i < rows.size():
			row.lock(false)
			row.present(rows[i], _bms, _motion)
		else:
			row.hide()

func _visit(index: int) -> void:
	if not _model:
		_status("select.demo_only")
	elif not _model.OpenSource(index):
		_status("download.link", UI.PINK)

func _install(index: int, difficulty: int) -> void:
	if not _model:
		_status("select.demo_only")
		return
	if _fetching >= 0:
		return
	_fetching = index
	_lock(true)
	_status("download.connecting", BLUE)
	_model.Install(index, difficulty)

func _lock(busy: bool) -> void:
	for button in [%Search, %Osu, %Bms, %Close]:
		button.disabled = busy
	%Query.editable = not busy
	%Pager.visible = not busy
	%Meter.visible = busy
	%Meter.value = 0
	%Meter.indeterminate = busy and _motion
	%Cancel.visible = busy
	%Cancel.disabled = false
	%Filters.lock(busy)
	for row in %Rows.get_children():
		row.lock(busy)

func _progress(received: int, total: int, checking: bool) -> void:
	if _fetching < 0:
		return
	if checking:
		%Meter.indeterminate = false
		%Meter.value = 100
		_status("download.checking", MINT)
		return
	if total > 0:
		var percent := 100.0 * received / total
		%Meter.indeterminate = false
		%Meter.value = percent
		_status("%.1f / %.1f MiB     %d%%" % [received / 1048576.0, total / 1048576.0, percent], BLUE)
	else:
		_status(tr("download.bytes") % (received / 1048576.0), BLUE)

func _cancel() -> void:
	if _fetching >= 0 and not %Cancel.disabled:
		%Cancel.disabled = true
		_status("download.canceling")
		_model.CancelTransfer()

func _saved(identity: String, title: String, existing: bool, problem: String) -> void:
	var index := _fetching
	_fetching = -1
	_lock(false)
	if problem:
		_status("download." + problem, UI.MUTED if problem == "canceled" else UI.PINK)
		return
	_identity = identity
	%Rows.get_child(index).mark_saved(true)
	if existing:
		_close(true)
	else:
		_status(tr("download.added") % title, MINT)

func _status(message: String, color := UI.MUTED) -> void:
	%Status.text = message
	%Status.tooltip_text = message
	%Status.add_theme_color_override("font_color", color)

func _close(browse: bool) -> void:
	if _fetching >= 0:
		return
	if _model:
		_model.ClearSearch()
	$Delay.stop()
	_waiting = false
	_drafts = ["", ""]
	%List.hide()
	%Query.text = ""
	_keyword = ""
	set_process_input(false)
	hide()
	closed.emit(_model != null and (browse or not _identity.is_empty()), _identity)

func _input(event: InputEvent) -> void:
	if not event is InputEventKey or not event.pressed or event.echo:
		return
	if event.keycode == KEY_ESCAPE:
		if _fetching >= 0:
			_cancel()
		else:
			_close(false)
	elif event.is_alt_pressed() and event.keycode in [KEY_LEFT, KEY_RIGHT]:
		_turn(-1 if event.keycode == KEY_LEFT else 1)
	elif event.keycode == KEY_F and event.is_command_or_control_pressed() and _fetching < 0:
		%Query.grab_focus()
		%Query.select_all()
	else:
		return
	get_viewport().set_input_as_handled()

func _gui_input(event: InputEvent) -> void:
	if event is InputEventMouseButton and event.pressed and event.button_index == MOUSE_BUTTON_LEFT:
		accept_event()
		_close(false)
