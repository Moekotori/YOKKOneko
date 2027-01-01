extends Node
## Offline stand-in. The lobby smoke test must never publish room or spectator codes to Discord.
class SocialStub extends RefCounted:
	signal EnabledChanged(enabled: bool)
	var Enabled := true
	var RoomShared := false
	var LiveShared := false
	var pending := {}
	var HasNotice: bool:
		get: return not pending.is_empty()
	var answer := false

	func ShareRoom(_model: Node) -> void:
		RoomShared = true

	func EndRoom() -> void:
		RoomShared = false

	func ShareLive(_model: Node, _stream: Node) -> void:
		LiveShared = true

	func EndLive() -> void:
		LiveShared = false

	func TakeNotice() -> Dictionary:
		var next := pending
		pending = {}
		return next

	func Answer(allow: bool) -> void:
		answer = allow

var Social := SocialStub.new()
var Contest := ""
var _page := ""
var _idle := false
var _received := {}

func LobbyPage(label: String) -> void:
	_page = label

func check_offer(lobby: Node, chart: Dictionary) -> bool:
	var inbox := preload("res://components/discord/inbox.tscn").instantiate()
	add_child(inbox)
	inbox.bind(Social, func() -> bool: return _idle)
	inbox.opened.connect(func(value: Dictionary) -> void: _received = value)
	Social.pending = {"service":lobby.model.ServiceTag(), "chart":chart.identity, "code":"ABCD1234",
		"spectate":false, "remaining":120000}
	inbox._poll()
	if inbox.visible:
		return false
	_idle = true
	inbox._poll()
	if not inbox.visible:
		return false
	inbox.get_node("%Accept").pressed.emit()
	lobby.accept_invite(_received)
	lobby._main()
	if lobby._invite.text != "ABCD1234" or lobby.model.InRoom():
		return false
	lobby.accept_invite(_received.merged({"service":"wrong"}, true))
	lobby._main()
	if not lobby._invite.text.is_empty():
		return false
	lobby.accept_invite(_received.merged({"spectate": true, "chart":"", "code":"ABCD12345678"}, true))
	lobby._main()
	var field: LineEdit = lobby.view.items.find_children("*", "LineEdit", true, false)[0]
	if _page != "live.title" or field.text != "ABCD12345678":
		return false
	lobby._live._back()
	Social.RoomShared = true
	Social.pending = {"request":"Guest", "remaining":120000}
	inbox._poll()
	inbox.get_node("%Accept").pressed.emit()
	Social.EndRoom()
	inbox.queue_free()
	return Social.answer

func toggle(lobby: Node, label: String) -> bool:
	for button: Button in lobby.view.items.find_children("*", "Button", true, false):
		if button.text == label:
			button.pressed.emit()
			return button.text == "discord.withdraw"
	return false
