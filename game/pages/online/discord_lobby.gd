extends RefCounted
## The user chooses a single session to advertise. Incoming links never change the server or sign in.

var _presence: Node
var _social: RefCounted
var _account: Node
var _stream: Node
var _sheet: Control
var _incoming: Dictionary = {}

func bind(presence: Node, account: Node, stream: Node, sheet: Control) -> void:
	_presence = presence
	_social = presence.Social
	_account = account
	_stream = stream
	_sheet = sheet
	stream.SharingEnded.connect(_social.EndLive)
	_social.EnabledChanged.connect(_on_enabled)

func _on_enabled(enabled: bool) -> void:
	if not enabled:
		clear()

func contest(match_play: bool, event: bool, daily: bool) -> void:
	if is_instance_valid(_presence):
		_presence.Contest = "discord.match" if match_play else ""
		if event:
			_presence.Contest = "event.daily" if daily else "discord.event"

func page(label: String) -> void:
	if is_instance_valid(_presence):
		if label != "net.room":
			_social.EndRoom()
		_presence.LobbyPage(label)

func room(row: Control, data: Dictionary) -> void:
	if not _social or not _social.Enabled:
		return
	if data.started or data.players.size() >= 8 or data.host != _account.Account():
		_social.EndRoom()
		return
	if _social.RoomShared:
		_social.ShareRoom(_account)
	_button(row, false)

func live(row: Control) -> void:
	if _social and _social.Enabled:
		_button(row, true)

func _button(row: Control, watch: bool) -> void:
	var toggle: Button = _sheet.button(row, "", Callable())
	var update := func() -> void:
		var active: bool = _social.LiveShared if watch else _social.RoomShared
		toggle.text = "discord.withdraw" if active else ("discord.broadcast" if watch else "discord.invite")
		toggle.tooltip_text = "discord.offer_hint"
	toggle.pressed.connect(func() -> void:
		if watch:
			if _social.LiveShared:
				_social.EndLive()
			else:
				_social.ShareLive(_account, _stream)
		elif _social.RoomShared:
			_social.EndRoom()
		else:
			_social.ShareRoom(_account)
		update.call()
	)
	update.call()

func accept(invite: Dictionary) -> void:
	_incoming = invite

func clear() -> void:
	_incoming = {}

func present(song: Dictionary, field: LineEdit, locate: Callable, watch: Callable) -> void:
	if _incoming.is_empty():
		return
	if not _social or not _social.Enabled or Time.get_ticks_msec() >= _incoming.expires:
		clear()
		return
	if _account.ServiceTag() != _incoming.service:
		_sheet.status("discord.server")
		return
	if _incoming.spectate:
		if _stream.Sharing():
			_sheet.status("discord.hosting")
			return
		var code: String = _incoming.code
		clear()
		watch.call(code)
	elif _account.InRoom():
		_sheet.status("discord.in_room")
	elif song.get("identity", "") != _incoming.chart:
		_sheet.action("discord.locate", locate.bind(_incoming.chart), true)
		_sheet.status("discord.different")
	elif is_instance_valid(field):
		field.text = _incoming.code
		_sheet.status("discord.confirm")
		clear()
