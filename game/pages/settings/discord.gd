extends Control

var _presence: Node
var _list: Control

func _ready() -> void:
	$Enable.toggled.connect(_toggle)
	$Poll.timeout.connect(_status)
	visibility_changed.connect(_refresh)
	_refresh()

func bind(presence: Node, list: Control) -> void:
	_presence = presence
	_list = list
	list.register_reset(self, _toggle.bind(presence.DefaultEnabled))
	_refresh()

func _toggle(enabled: bool) -> void:
	if _presence:
		_presence.SetEnabled(enabled)
	_refresh()

func _refresh() -> void:
	var enabled: bool = _presence != null and _presence.Enabled
	$Enable.disabled = _presence == null
	$Enable.sync(enabled)
	if _presence:
		_list.changed(self, enabled != _presence.DefaultEnabled)
	if enabled and is_visible_in_tree():
		$Poll.start()
	else:
		$Poll.stop()
	_status()

func _status() -> void:
	$Hint.text = _presence.Status if _presence else "discord.hint"
