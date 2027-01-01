extends Node

signal closed
signal launch(index: int, details: Dictionary)
signal profile
signal located(index: int)
var _live := preload("res://pages/online/live_panel.gd").new()
var _discord := preload("res://pages/online/discord_lobby.gd").new()
var _catalog: Node
var _mods: Node
var _rules: Node
var _post_status := ""

const UI := preload("res://pages/song_select/palette.gd")
const SETTINGS := "user://community.cfg"
const SKY := Color("74deef")
@onready var model := $Model
@onready var view := $View
var _settings := ConfigFile.new()
var _song: Dictionary
var _motion := true
var _endpoint: LineEdit
var _name: LineEdit
var _password: LineEdit
var _invite: LineEdit
var _last: Dictionary
var _armed := false
var _match := false
var _from_results := false
var _sent := false
var _leaving := false
var _screen := ""

func bind_discord(presence: Node) -> void:
	_discord.bind(presence, model, $Live, view)
	_live.discord = _discord

func accept_invite(invite: Dictionary) -> void:
	_discord.accept(invite)

func _ready() -> void:
	_live.bind(view, $Live, model, _main)
	$Events.back.connect(_main)
	$Events.launch.connect(launch.emit)
	$Events.located.connect(located.emit)
	_settings.load(SETTINGS)
	model.Completed.connect(_completed)
	view.dismissed.connect(_dismiss)
	$Refresh.timeout.connect(_poll)

func active() -> bool:
	return view.visible

func open(catalog: Node, song: Dictionary, mods: Node, rules: Node, motion: bool, result := false) -> void:
	_catalog = catalog
	_mods = mods
	_rules = rules
	$Events.bind(view, model, catalog, song)
	_song = song
	_motion = motion
	_from_results = result
	_sent = false
	_leaving = false
	_armed = false
	model.SelectGame(catalog, song.get("index", -1), mods, rules, song.get("replay", ""))
	_main()

func _main() -> void:
	_discord.page("net.title")
	_invite = null
	$Refresh.stop()
	_last = {}
	if not model.Account():
		_login()
		return
	var hint: String = _song.get("title", "net.select")
	if _song.has("version"):
		hint += "   /   " + str(_song.version)
	_screen = "main"
	view.present("net.title", hint, Vector2(1130, 806), _motion)
	var tools: HBoxContainer = view.row()
	view.button(tools, "event.title", _events, true).size_flags_horizontal = Control.SIZE_EXPAND_FILL
	view.button(tools, "live.title", _watch).size_flags_horizontal = Control.SIZE_EXPAND_FILL
	var notice: String = $Events.notice()
	if notice or _post_status:
		view.status(notice if notice else _post_status)
		_post_status = ""
	elif model.Restriction:
		view.status("net.err.automation" if model.Restriction == "automation" else "net.practice")
	view.heading.display("%s    /    %s", [&"net.title", model.Account()])
	if model.InRoom():
		view.action("net.room", _command.bind("poll"), true)
		if model.HasChart():
			view.action("queue.add", _command.bind("enqueue"))
	if model.HasChart():
		var board: HBoxContainer = view.row()
		view.label(board, "net.board_hint", SKY, 20)
		view.button(board, "net.board", _board, true)
		if _can_post():
			_share_row()
		if not _from_results and not model.InRoom():
			view.paragraph(view.items, "net.room_hint", UI.MUTED, 19)
			var row: HBoxContainer = view.row()
			_invite = _field(row, "net.invite", 8)
			view.button(row,"net.join",_join)
			view.button(row,"net.create",_command.bind("create"),true)
	view.action("net.logout",_logout)
	if not _from_results:
		view.action("stats.title",_profile)
	if model.Busy():
		view.status("net.pending")
	elif not _from_results:
		_discord.present(_song, _invite, _locate, _watch)

func _watch(code := "") -> void:
	if not model.Busy():
		_discord.page("live.title")
		_screen = "live"
		_live.open(code)

func _events() -> void:
	if not model.Busy():
		_discord.page("event.title")
		_screen = "events"
		$Events.show_list()

func _can_post() -> bool:
	return model.CanPost() and not _sent and (not _from_results or not str(_song.get("replay","")).is_empty())

func _share_row() -> void:
	var row: HBoxContainer = view.row()
	view.paragraph(row, "net.share_tip")
	view.button(row, "net.share" if _from_results else "net.best", _share, true)

func _field(row: Control, hint: String, limit: int) -> LineEdit:
	var edit := LineEdit.new()
	row.add_child(edit)
	edit.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	edit.placeholder_text = hint
	edit.max_length = limit
	edit.custom_minimum_size = Vector2(360, 54)
	return edit

func _login() -> void:
	_screen = "login"
	view.present("net.title","net.description",Vector2(940, 630),_motion)
	var host: HBoxContainer = view.row()
	view.label(host,"net.server")
	_endpoint = _field(host,"net.address",256)
	_endpoint.text = str(_settings.get_value("server","url","http://127.0.0.1:5089"))
	var account: HBoxContainer = view.row()
	view.label(account,"net.name")
	_name = _field(account,"net.name_hint",20)
	var password: HBoxContainer = view.row()
	view.label(password,"net.password")
	_password = _field(password,"net.password_hint",128)
	_password.secret = true
	_password.text_submitted.connect(func(_text: String) -> void: _auth(false))
	view.paragraph(view.items, "net.session")
	view.action("net.login",_auth.bind(false),true)
	view.action("net.register",_auth.bind(true))
	if not _from_results:
		view.action("stats.title",_profile)

func _auth(register: bool) -> void:
	if model.Busy():
		return
	_settings.set_value("server", "url", _endpoint.text.strip_edges())
	view.status("net.pending")
	var secret := _password.text
	_password.clear()
	model.Login(_endpoint.text, _name.text, secret, register)

func _logout() -> void:
	if not model.Busy():
		_discord.clear()
		_discord.page("net.title")
		view.status("net.pending")
		$Live.StopStream()
		model.Logout()

func _board() -> void:
	if not model.Busy():
		view.status("net.pending")
		model.Board()

func _show_board(data: Dictionary) -> void:
	_discord.page("net.board")
	$Refresh.stop()
	_screen = "board"
	view.present("net.board", "%s    ·    %s" % [data.title,data.rules], Vector2(1070,785),_motion)
	if data.rows.is_empty():
		view.label(view.row(),"net.no_scores",UI.MUTED)
	var pos := 0
	for row: Dictionary in data.rows:
		pos += 1
		_standing(row, pos)
	if _can_post():
		_share_row()
	view.action("net.back",_main)
	view.action("net.refresh",_board)

func _standing(player: Dictionary, pos := 0) -> void:
	var row: HBoxContainer = view.row()
	if pos:
		var rank: Label = view.label(row, "%02d" % pos, UI.MUTED)
		rank.size_flags_stretch_ratio = 0.27
	view.label(row, player.name, UI.PINK if player.name == model.Account() else UI.LIGHT)
	if player.has("score"):
		view.label(row, "%07d" % player.score, SKY)
		view.label(row, "%.2f%%" % player.accuracy)
		view.label(row, "%d×" % player.combo, UI.MUTED)
	else:
		view.label(row, "net.ready" if player.ready else "net.wait", SKY if player.ready else UI.MUTED)

func _profile() -> void:
	view.close()
	profile.emit()

func _share() -> void:
	if not model.Busy() and _can_post():
		view.status("net.pending")
		model.Share(_match and _from_results)

func _join() -> void:
	if not model.Busy():
		view.status("net.pending")
		model.Room("join",_invite.text.strip_edges().to_upper())

func _command(action: String) -> void:
	if model.Busy():
		return
	if action == "ready":
		_armed = true
	elif action in ["leave","unready"]:
		_armed = false
	if action != "poll":
		view.status("net.pending")
	model.Room(action, "")

func _poll() -> void:
	if view.visible and _screen == "room" and model.InRoom():
		_command("poll")
	else:
		$Refresh.stop()

func _room(data: Dictionary) -> void:
	if data.is_empty():
		_main()
		return
	if not data.started and _armed:
		for player: Dictionary in data.players:
			if player.name == model.Account() and not player.ready:
				_armed = false
	if _armed and data.started and not _from_results and data.chart == _song.get("identity",""):
		_armed = false
		if model.StartDelay() < 1500:
			_present_room(data)
			view.status("net.late")
			return
		_match = true
		model.MarkStart()
		var details := _song.duplicate()
		details["match"] = true
		view.close()
		launch.emit(details.index, details)
		return
	_present_room(data)

func _present_room(data: Dictionary) -> void:
	if _last == data and _screen == "room":
		return
	_last = data
	_discord.page("net.room")
	_discord.clear()
	_screen = "room"
	view.present("net.room", "%s    ·    %s" % [data.title,data.rules], Vector2(980, 800), false)
	view.heading.display("%s   /   %s", [&"net.room", data.code])
	var listed: HBoxContainer = view.row()
	view.label(listed, "net.owner", UI.PINK, 22, [data.host])
	view.button(listed, "net.copy", func() -> void: DisplayServer.clipboard_set(data.code))
	_discord.room(listed, data)
	var ready := false
	for player: Dictionary in data.players:
		_standing(player)
		if player.name == model.Account():
			ready = player.ready
	if data.chart != _song.get("identity", ""):
		view.button(view.row(), "queue.find", _locate.bind(data.chart), true)
	if not data.started and not model.HasChart() and model.Restriction:
		view.status("net.err.automation" if model.Restriction == "automation" else "net.practice")
	elif not data.started and model.HasChart() and not _from_results and data.chart == _song.get("identity", ""):
		view.action("net.cancel" if ready else "net.ready",_command.bind("unready" if ready else "ready"),true)
		view.status("queue.auto")
	elif data.started:
		if _from_results and _match and _can_post():
			_share_row()
		if data.host == model.Account():
			view.action("net.reset", _command.bind("reset"))
	preload("res://pages/online/room_queue.gd").present(view, data, data.host == model.Account(), _command)
	view.action("net.leave",_command.bind("leave"))
	$Refresh.start()

func _locate(chart: String) -> void:
	$Refresh.stop()
	$Events.locate(chart)

func bind_round(round_source: Node) -> void:
	$Live.Bind(round_source)

func prepare(round_source: Node, details: Dictionary) -> void:
	if not details.get("match", false):
		solo()
	if not details.get("event_round", false):
		$Events.abandon()
	round_source.EventRound = details.get("event_round", false)
	_discord.contest(_match, round_source.EventRound, details.get("daily", false))
	round_source.Schedule(model.StartDelay() if _match else 0)
	$Live.Song(details.get("title", ""))

func finish(result: Dictionary) -> void:
	$Events.finish(result)
	if _match and model.InRoom() and result.get("replay", ""):
		model.SelectGame(_catalog, result.index, _mods, _rules, result.replay)
		if model.CanPost():
			model.Share(true)
	solo()

func abandon() -> void:
	_discord.contest(false, false, false)
	$Events.abandon()
	solo()

func end_stream() -> void:
	if $Live.Sharing():
		$Live.StopStream()

func _dismiss() -> void:
	_discord.page("net.title")
	_live.dismiss()
	$Events.dismiss()
	$Refresh.stop()
	if is_instance_valid(_password):
		_password.clear()
	_leaving = _armed
	_armed = false
	if _leaving and not model.Busy():
		_command("leave")
	closed.emit()

func solo() -> void:
	_match = false
	model.ClearStart()

func _completed(action: String, data: Dictionary, problem: String) -> void:
	if not view.visible:
		if action == "submit":
			_post_status = "net.err." + problem if problem else "event.posted"
		if _leaving and model.InRoom() and action != "leave":
			_command("leave")
		return
	if problem:
		_discord.page("net.title")
		_last = {}
		if action == "ready":
			_armed = false
		$Refresh.stop()
		if not model.Account() and _screen != "login":
			_login()
		var key := "net.err." + problem
		view.status(key if tr(key) != key else "net.err.server")
		if _screen == "room":
			view.action("net.back", _main)
		return
	if action == "login":
		_settings.save(SETTINGS)
	if action == "submit":
		_sent = true
		if _match and model.InRoom():
			_last = {}
			_command("poll")
			return
	if action in ["board","submit"]:
		_show_board(data)
	elif action in ["login","logout","leave"]:
		_main()
	else:
		_room(data)
