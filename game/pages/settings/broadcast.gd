extends Control
## The app owns the listener. The drawer displays its confirmed state.
var _output: Node
var _list: Control
const DEFAULT_PORT := 24056

func _ready() -> void:
	$Enable.toggled.connect(_toggle)
	$Port.value_changed.connect(_port_changed)
	$Actions/Studio.pressed.connect(_studio)
	$Actions/Obs.pressed.connect(_copy.bind(true))
	$Actions/Socket.pressed.connect(_copy.bind(false))
	$Notice.timeout.connect(_refresh)
	$Port.get_line_edit().theme_type_variation = &"Value"
	_refresh()

func bind(output: Node, list: Control) -> void:
	_output = output
	_list = list
	list.register_reset(self, _reset)
	_refresh()

func _reset() -> void:
	if _output:
		_output.SetEnabled(false, DEFAULT_PORT)
	_refresh()

func _port_changed(port: float) -> void:
	if _output and not _output.Running and int(port) != _output.Port:
		_output.SetEnabled(false, int(port))
		_refresh()

func _toggle(enabled: bool) -> void:
	if _output:
		$Notice.stop()
		if enabled:
			$Port.apply()
		_output.SetEnabled(enabled, int($Port.value))
	_refresh()

func _refresh() -> void:
	var active: bool = _output != null and _output.Running
	$Enable.disabled = _output == null
	$Enable.sync(active)
	$Port.editable = _output != null and not active
	$Actions.visible = active
	custom_minimum_size.y = 144 if active else 92
	$Hint.text = "broadcast.hint"
	if _output:
		$Port.set_value_no_signal(_output.Port)
		if active:
			$Hint.text = _output.Url
		if _output.Issue:
			$Hint.text = _output.Issue
		_list.changed(self, active or _output.Port != DEFAULT_PORT)

func _studio() -> void:
	if _output and _output.Running:
		OS.shell_open(_output.Url + "?lang=" + TranslationServer.get_locale().uri_encode())

func _copy(obs: bool) -> void:
	if not _output or not _output.Running:
		return
	var address: String = _output.Url + "overlay" if obs else _output.SocketUrl
	DisplayServer.clipboard_set(address)
	$Hint.text = "broadcast.copied" if DisplayServer.clipboard_get() == address else address
	$Notice.start()
