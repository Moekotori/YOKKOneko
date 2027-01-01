extends Node

signal back
signal launch(index: int, details: Dictionary)
signal located(index: int)
const UI := preload("res://pages/song_select/palette.gd")
@onready var source := $Source
var _view: Control
var _account: Node
var _catalog: Node
var _song: Dictionary
var _draft := {}
var _owner := ""
var _name := ""
var _limits := [24, 16, 3]
var _id := ""
var _entry := ""
var _daily := false
var _active := false
var _notice := ""

func _ready() -> void:
	source.Done.connect(_done)

func bind(sheet: Control, account: Node, catalog: Node, song: Dictionary) -> void:
	_view = sheet
	_account = account
	_catalog = catalog
	_song = song

func dismiss() -> void:
	if _active:
		source.Cancel()
	_active = false

func show_list() -> void:
	if source.Busy():
		_view.status("net.pending")
		return
	if _owner != _account.Account():
		_owner = _account.Account()
		_draft.clear()
		_name = ""
	_active = true
	_load("")

func _load(id: String) -> void:
	if source.Busy():
		return
	_id = id
	_view.present("event.title", "net.pending", Vector2(1180, 790), false)
	source.ListEvents(_account, id)

func _done(action: String, data: Dictionary, error: String) -> void:
	if action == "submit":
		_notice = "net.err." + error if error else "event.posted"
		if _view.visible:
			_view.status(_notice)
		return
	if not _active or not _view.visible:
		return
	if error:
		_view.status("net.err." + error if tr("net.err." + error) != "net.err." + error else "net.err.server")
		if _view.actions.get_child_count() == 0:
			_view.action("net.back", _exit)
		return
	if action == "locate":
		_view.close()
		located.emit(data.song.index)
	elif action == "start":
		_entry = data.entry
		var song: Dictionary = data.song
		song.event_round = true
		song.daily = _daily
		_view.close()
		launch.emit(song.index, song)
	elif action == "list":
		_view.present("event.title", "event.hint", Vector2(1160, 780), false)
		_view.label(_view.row(), "event.streak", UI.PINK, 22, [data.streak])
		for item: Dictionary in data.events:
			var row: HBoxContainer = _view.row()
			var daily: bool = item.host == ""
			var caption := tr("event.daily") + "   ·   " + str(item.title) if daily else str(item.title)
			var label: Label = _view.label(row, "%s", UI.PINK if daily else UI.LIGHT, 22, [caption])
			label.tooltip_text = caption
			_view.label(row, "%s", UI.MUTED, 18, [_end(item.ends)])
			_view.button(row, "event.open", _load.bind(item.id))
		_view.action("net.back", _exit)
		_view.action("event.build", _editor, true)
	else:
		if action == "create":
			_draft.clear()
			_name = ""
		_detail(data)

func _end(stamp: int) -> String:
	return Time.get_datetime_string_from_unix_time(stamp, true).left(16) + " UTC"

func _exit() -> void:
	dismiss()
	back.emit()

func _detail(data: Dictionary) -> void:
	var event: Dictionary = data.events[0]
	_id = event.id
	_daily = event.host == ""
	_view.present("event.title", "event.rules", Vector2(1260, 864), false)
	var caption := str(event.title)
	if not event.host:
		caption = tr("event.daily") + "   ·   " + caption
	else:
		caption += "   ·   " + str(event.host)
	_view.heading.display("%s", [caption])
	_view.label(_view.row(), "event.ends", UI.MUTED, 19, [_end(event.ends), str(event.players) if event.players else "∞"])
	for song: Dictionary in data.songs:
		var line: HBoxContainer = _view.row()
		var name_label: Label = _view.label(line, "%s", UI.LIGHT, 20, [song.title])
		name_label.size_flags_stretch_ratio = 2
		name_label.tooltip_text = song.title
		_view.label(line, "event.used", UI.MUTED, 18, [song.used, str(event.tries) if event.tries else "∞", str(song.best) if song.best >= 0 else "—"])
		var play: Button = _view.button(line, "event.start", _start.bind(song.chart), true)
		play.disabled = event.tries > 0 and song.used >= event.tries
	_view.label(_view.row(), "net.board", UI.PINK)
	if data.scores.is_empty():
		_view.label(_view.row(), "net.no_scores", UI.MUTED)
	var rank := 0
	for score: Dictionary in data.scores:
		rank += 1
		var line: HBoxContainer = _view.row()
		_view.label(line, "%02d   %s" % [rank, score.player])
		_view.label(line, "%d / %d" % [score.finished, event.count], UI.MUTED)
		_view.label(line, str(score.points), UI.PINK)
	_view.action("net.back", _load.bind(""))
	_view.action("net.refresh", _load.bind(_id))

func _editor() -> void:
	_view.present("event.build", "event.edit_hint", Vector2(1140, 784), false)
	var line: HBoxContainer = _view.row()
	var title := LineEdit.new()
	title.max_length = 48
	title.placeholder_text = "event.name"
	title.text = _name
	title.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	title.text_changed.connect(func(value: String) -> void: _name = value)
	line.add_child(title)
	var add: Button = _view.button(line, "event.add", _add, true)
	add.disabled = not _song.has("identity") or _draft.has(_song.identity) or _draft.size() >= 16
	var limits: HBoxContainer = _view.row()
	for i in 3:
		_view.label(limits, ["event.hours", "event.players", "event.tries"][i], UI.MUTED, 18)
		var box := SpinBox.new()
		box.min_value = [1, 2, 1][i]
		box.max_value = [168, 128, 50][i]
		box.value = _limits[i]
		box.custom_minimum_size.x = 126
		box.value_changed.connect(_limit.bind(i))
		limits.add_child(box)
	for key: String in _draft:
		var row: HBoxContainer = _view.row()
		_view.label(row, "%s", UI.LIGHT, 19, [_draft[key]])
		_view.button(row, "event.remove", _remove.bind(key))
	_view.action("net.back", show_list)
	_view.action("event.more", _view.close)
	_view.action("event.publish", _publish, true).disabled = _draft.is_empty()

func _limit(value: float, index: int) -> void:
	_limits[index] = int(value)

func _add() -> void:
	_draft[_song.identity] = "%s   ·   %s" % [_song.title, _song.version]
	_editor()

func _remove(key: String) -> void:
	_draft.erase(key)
	_editor()

func _publish() -> void:
	if _name.strip_edges().is_empty():
		_view.status("event.name")
		return
	if not source.Busy():
		_view.status("net.pending")
		source.Create(_account, _name, PackedStringArray(_draft.keys()), _limits[0], _limits[1], _limits[2])

func _start(chart: String) -> void:
	if not source.Busy():
		_view.status("net.pending")
		source.StartEntry(_account, _catalog, _id, chart)

func locate(chart: String) -> void:
	if not source.Busy():
		_active = true
		source.Locate(_account, _catalog, chart)

func finish(result: Dictionary) -> void:
	if _entry.is_empty():
		return
	if result.get("replay", "") and not result.get("watched", true):
		source.Submit(_account, _catalog, _id, _entry, result.index, result.replay)
	else:
		_notice = "event.no_score"
	_entry = ""

func abandon() -> void:
	_entry = ""

func notice() -> String:
	var value := _notice
	_notice = ""
	return value
