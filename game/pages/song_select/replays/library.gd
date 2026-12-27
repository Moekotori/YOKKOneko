extends ColorRect

signal watch_requested(path: String)
signal browse_requested(folder: bool)
signal count_changed(count: int)
const ROW := preload("res://pages/song_select/replays/row.tscn")
const UI := preload("res://pages/song_select/palette.gd")
const PAGE := 6
const CURRENT := 1
const PENDING := 3
@onready var _entrance := preload("res://components/panel_entrance.gd").new(self, $Panel)
var _current := -1
var _filter := 0
var _first := 0
var _total := 0
var _motion := true
var _origin: Control
var _direct := false

func _ready() -> void:
	$Sync.started.connect(_started)
	$Sync.available.connect(_available)
	$Sync.changed.connect(_changed)
	$Sync.watch_requested.connect(_watch)
	%Records.Progressed.connect(_progress)
	%Records.Listed.connect(_listed)
	%Close.pressed.connect(close)
	%Files.pressed.connect(browse_requested.emit.bind(false))
	%Directory.pressed.connect(browse_requested.emit.bind(true))
	%Scan.pressed.connect(_scan)
	%Auto.pressed.connect(_automatic)
	%Sources.pressed.connect(func() -> void: $Folders.open($Sync.preferences, _motion))
	$Folders.folders_changed.connect(_folders_changed)
	$ImportDelay.timeout.connect(func() -> void:
		if _direct and not visible and %Records.Busy:
			present(_motion)
	)
	%Issues.pressed.connect(func() -> void: $IssuesDialog.popup_centered())
	%Prev.pressed.connect(_move.bind(-1))
	%Next.pressed.connect(_move.bind(1))
	%Search.text_changed.connect(func(_value: String) -> void: $SearchDelay.start())
	$SearchDelay.timeout.connect(_reset)
	for tab in %Tabs.get_children():
		tab.pressed.connect(_choose.bind(tab.get_index()))
	resized.connect(_fit)
	var local := theme.duplicate() as Theme
	local.set_stylebox("focus", "Button", UI.panel(Color.TRANSPARENT, 14, UI.PINK))
	theme = local

func bind(catalog: Node) -> void:
	$Sync.bind(catalog)

func schedule() -> void:
	$Sync.schedule()

func release() -> void:
	close()
	$Sync.release()
	_current = -1
	_direct = false
	%Summary.text = ""
	_total = 0
	count_changed.emit(0)

func selection(chart: Dictionary) -> void:
	var index: int = chart.get("index", -1)
	if index != _current:
		$Sync.navigated()
	_current = index
	count_changed.emit(%Records.ForChart(_current))

func present(motion: bool, current_only := false) -> void:
	_motion = motion
	if not visible:
		_origin = get_viewport().gui_get_focus_owner()
		show()
		_fit()
		_entrance.play(motion)
		%Close.grab_focus()
	%Search.clear()
	%Tabs.get_child(CURRENT).disabled = _current < 0
	_choose(CURRENT if current_only and _current >= 0 else 0)
	_update_auto()
	if %Records.Busy:
		_started()
	elif $Sync.report.is_empty():
		$Sync.refresh()
	else:
		_report($Sync.report)

func import_files(paths: PackedStringArray, motion: bool, direct := false) -> void:
	_motion = motion
	_direct = direct and paths.size() == 1
	$ImportDelay.stop()
	$Sync.import_files(paths, _direct)
	if not visible:
		if _direct:
			$ImportDelay.start()
		else:
			present(motion)

func _changed(report: Dictionary, manual: bool) -> void:
	$ImportDelay.stop()
	count_changed.emit(%Records.ForChart(_current))
	if manual and _direct and not report.get("file", ""):
		present(_motion)
	_direct = false
	if not visible:
		return
	_report(report)
	if manual:
		%Search.clear()
		_choose(PENDING if report.get("pending", false) else 0)
	else:
		_request()

func _available(report: Dictionary) -> void:
	count_changed.emit(%Records.ForChart(_current))
	%Summary.display("replays.summary", [report.ready, report.total])
	if visible:
		_request()

func _started() -> void:
	%Scan.text = "replays.stop"
	%Issues.hide()
	$IssuesDialog.set_reasons(PackedStringArray())
	%Status.display("replays.scanning")
	if not _total:
		%EmptyTitle.text = "replays.scanning"

func _progress(done: int, total: int) -> void:
	if visible:
		%Status.display("replays.progress", [done, total])

func _report(data: Dictionary) -> void:
	%Scan.text = "replays.scan"
	var reasons := PackedStringArray([data.failure] if data.has("failure") else data.issues)
	%Issues.visible = not reasons.is_empty()
	$IssuesDialog.set_reasons(reasons)
	if data.has("failure"):
		%Status.display(data.failure)
		return
	%Summary.display("replays.summary", [data.ready, data.total])
	%Status.display("replays.result", [data.added, data.duplicates, data.skipped],
		"replays.limit" if data.limited else "")

func _scan() -> void:
	_direct = false
	if %Records.Busy:
		$Sync.cancel()
		%Scan.text = "replays.scan"
		%Status.display("replays.stopped")
		_request()
	else:
		$Sync.refresh(true)

func _automatic() -> void:
	if not $Sync.preferences.change(not $Sync.preferences.automatic):
		%Status.display("studio.save_error")
		return
	_update_auto()
	if not $Sync.preferences.automatic and %Records.Busy and not $Sync.importing:
		_scan()
	elif $Sync.preferences.automatic:
		$Sync.refresh()

func _folders_changed() -> void:
	if $Sync.preferences.automatic:
		$Sync.refresh()

func _update_auto() -> void:
	%Auto.text = "replays.auto_on" if $Sync.preferences.automatic else "replays.auto_off"
	%Auto.add_theme_color_override("font_color", UI.PINK if $Sync.preferences.automatic else UI.MUTED)

func _choose(index: int) -> void:
	_filter = index
	for tab: Button in %Tabs.get_children():
		tab.add_theme_color_override("font_color", UI.PINK if tab.get_index() == index else UI.LIGHT)
	%Tip.text = "replays.match_hint" if index == PENDING else "replays.tip"
	_reset()

func _reset() -> void:
	_first = 0
	_request()

func _request() -> void:
	$SearchDelay.stop()
	if visible:
		%Records.ListPage(_filter, _current, %Search.text, _first, PAGE)

func _listed(rows: Array, total: int) -> void:
	if not visible:
		return
	if _first > 0 and _first >= total:
		_reset()
		return
	_total = total
	%Empty.visible = not total
	%Rows.visible = total > 0
	%EmptyTitle.text = "replays.scanning" if %Records.Busy else "replays.empty"
	%EmptyHint.text = "replays.hint" if _filter == 0 and not %Search.text else "replays.no_matches"
	%Results.scroll_vertical = 0
	while %Rows.get_child_count() < rows.size():
		var item := ROW.instantiate()
		%Rows.add_child(item)
		item.watch_requested.connect(_watch)
		item.rival_requested.connect(_rival)
	for i in %Rows.get_child_count():
		var row := %Rows.get_child(i)
		if i < rows.size():
			row.present(rows[i])
		else:
			row.hide()
	%Counter.text = "%d / %d" % [floori(float(_first) / PAGE) + 1, maxi(1, ceili(float(total) / PAGE))]
	%Prev.disabled = _first == 0
	%Next.disabled = _first + PAGE >= total

func _move(step: int) -> void:
	var first := _first + step * PAGE
	if first >= 0 and first < _total:
		_first = first
		_request()

func _rival(path: String) -> void:
	if %Records.ToggleRival(path):
		%Tip.text = "race.hint"
		_request()

func _watch(path: String) -> void:
	close()
	watch_requested.emit(path)

func _fit() -> void:
	var actual := (size - Vector2(48, 48)).min(Vector2(1228, 854))
	$Panel.size = actual
	$Panel.position = (size - actual) * 0.5

func close() -> void:
	$ImportDelay.stop()
	$Sync.dismiss()
	_direct = false
	if not visible:
		return
	$Folders.close()
	$SearchDelay.stop()
	$IssuesDialog.hide()
	hide()
	if is_instance_valid(_origin) and _origin.is_visible_in_tree():
		_origin.grab_focus()

func _input(event: InputEvent) -> void:
	if not is_visible_in_tree() or $IssuesDialog.visible or $Folders.visible:
		return
	if event is InputEventKey and event.pressed and not event.echo:
		match event.keycode:
			KEY_ESCAPE: close()
			KEY_PAGEUP: _move(-1)
			KEY_PAGEDOWN: _move(1)
			_: return
		get_viewport().set_input_as_handled()
	elif event is InputEventMouseButton and event.pressed and event.button_index == MOUSE_BUTTON_XBUTTON1:
		close()
		get_viewport().set_input_as_handled()

func _gui_input(event: InputEvent) -> void:
	if event is InputEventMouseButton and event.pressed and event.button_index == MOUSE_BUTTON_LEFT:
		accept_event()
		close()
