extends Node
## F6 in the editor. Up/down cycle judge profiles on one fixed set of inputs.

var _sample := preload("res://dev/ResultSample.cs").new()
var _styles: PackedStringArray = _sample.Styles()
var _index := _styles.find("OsuLazer")
var _result: Dictionary
@onready var _card := $Overlay/Card

func _ready() -> void:
	$Studio.bind($Sheet, $Overlay.report, null)
	_card.analysis_requested.connect(func() -> void: $Studio.report(_result, true))
	_card.retry_requested.connect(_present)
	_card.leave_requested.connect(get_tree().quit)
	_present()

func _present() -> void:
	_result = _sample.Play(_styles[_index])
	$Overlay.present(_result, "R", "", preload("res://assets/home/blue-signal.png"), true)

func _input(event: InputEvent) -> void:
	if _card.editing_layout() and _card.editor_input(event):
		get_viewport().set_input_as_handled()

func _unhandled_key_input(event: InputEvent) -> void:
	if $Sheet.visible or _card.editing_layout() or not event is InputEventKey or not event.pressed:
		return
	if $Overlay.report.visible:
		if event.keycode == KEY_ESCAPE:
			$Overlay.report.close()
		return
	if event.keycode in [KEY_UP, KEY_DOWN]:
		_index = wrapi(_index + (1 if event.keycode == KEY_DOWN else -1), 0, _styles.size())
		_present()
	elif event.keycode == KEY_ESCAPE:
		get_tree().quit()
	else:
		_card.navigate(event)
