extends PanelContainer
## A non-modal prompt. It never steals keyboard focus or interrupts a round.
signal opened(invite: Dictionary)
var _social: RefCounted
var _available: Callable
var _notice: Dictionary = {}

func bind(social: RefCounted, available: Callable) -> void:
	_social = social
	_available = available
	_social.EnabledChanged.connect(_enabled)
	%Accept.pressed.connect(_reply.bind(true))
	%Decline.pressed.connect(_reply.bind(false))
	$Poll.timeout.connect(_poll)
	_enabled(_social.Enabled)

func _enabled(active: bool) -> void:
	if active:
		$Poll.start()
	else:
		$Poll.stop()
		_notice.clear()
		hide()

func _valid() -> bool:
	return _social.Enabled and not _notice.is_empty() and Time.get_ticks_msec() < _notice.expires \
		and (not _notice.has("request") or _social.RoomShared)

func _poll() -> void:
	if not _valid():
		hide()
		if not _social.HasNotice:
			return
		_notice = _social.TakeNotice()
		if _notice.is_empty():
			return
		_notice.expires = Time.get_ticks_msec() + _notice.remaining
		if _notice.has("request"):
			%Message.display("discord.request", [_notice.request])
			%Accept.text = "discord.allow"
		else:
			%Message.display("discord.watch_offer" if _notice.spectate else "discord.room_offer")
			%Accept.text = "discord.open"
	visible = _notice.has("request") or _available.call()

func _reply(allow: bool) -> void:
	if not _valid():
		hide()
		return
	if _notice.has("request"):
		_social.Answer(allow)
	elif allow:
		if not _available.call():
			hide()
			return
		opened.emit(_notice.duplicate())
	_notice.clear()
	hide()
