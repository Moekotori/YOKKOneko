extends RefCounted

const Watch := preload("res://pages/online/watch.gd")
var _sheet: Control
var _stream: Node
var _account: Node
var _return: Callable
var _watch: Control
var _visible := false
var discord: RefCounted

func bind(sheet: Control, stream: Node, account: Node, back: Callable) -> void:
	_sheet = sheet
	_stream = stream
	_account = account
	_return = back
	stream.Updated.connect(_updated)

func open(initial_code := "") -> void:
	_visible = true
	_sheet.present("live.title", "live.hint", Vector2(1000, 548), false)
	if _stream.Sharing():
		var row: HBoxContainer = _sheet.row()
		var code: String = _stream.Sharing()
		_sheet.label(row, code)
		_sheet.button(row, "net.copy", func() -> void: DisplayServer.clipboard_set(code))
		if discord:
			discord.live(row)
		_sheet.action("live.stop", _stop)
		_sheet.action("live.select", _sheet.close, true)
	else:
		var row: HBoxContainer = _sheet.row()
		var code := LineEdit.new()
		code.max_length = 12
		code.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		code.placeholder_text = "live.code"
		code.text = initial_code
		row.add_child(code)
		_sheet.button(row, "live.watch", _watch_player.bind(code), true)
		_sheet.action("live.host", _host)
	_sheet.action("net.back", _back)

func _host() -> void:
	_sheet.status("net.pending")
	_stream.ConnectStream(_account, "")

func _watch_player(code: LineEdit) -> void:
	var invite := code.text.strip_edges().to_upper()
	if invite.length() != 12:
		_sheet.status("live.code")
		return
	_sheet.present("live.title", "live.silent", Vector2(1150, 865), false)
	_watch = Watch.new()
	_watch.custom_minimum_size.y = 560
	_watch.clip_contents = true
	_sheet.items.add_child(_watch)
	_sheet.action("net.back", _stop)
	_stream.ConnectStream(_account, invite)

func _updated(info: Dictionary, error: String) -> void:
	if not _visible:
		return
	if error:
		open()
		_sheet.status("net.err." + error)
	elif info.hosting:
		open()
	elif is_instance_valid(_watch):
		_watch.update_frame(info)

func _stop() -> void:
	_stream.StopStream()
	open()

func dismiss() -> void:
	if _visible and not _stream.Sharing():
		_stream.StopStream()
	_visible = false

func _back() -> void:
	dismiss()
	_return.call()
