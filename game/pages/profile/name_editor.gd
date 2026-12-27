extends HBoxContainer

signal changed(value: String)

const PlayerName := preload("res://app/player_name.gd")
var _name := PlayerName.new()
@onready var _field: LineEdit = $Input

func _ready() -> void:
	_field.max_length = PlayerName.LIMIT
	_field.text_changed.connect(_edited)
	_field.text_submitted.connect(func(text: String) -> void:
		# A paste and Enter can arrive before the deferred text_changed signal.
		_edited(text)
		_save()
	)
	$Save.pressed.connect(_save)
	reset()
	# The containing page connects to the profile after its children are ready.
	if not _name.value.is_empty():
		changed.emit.call_deferred(_name.value)

func reset() -> void:
	_field.text = _name.value
	_edited(_field.text)

func _edited(text: String) -> void:
	var next := PlayerName.normalize(text)
	$Save.disabled = next.is_empty() or next == _name.value
	$Save.text = "profile.save"

func _save() -> void:
	if $Save.disabled:
		return
	if _name.save(_field.text) != OK:
		$Error.popup_centered()
		return
	reset()
	$Save.text = "profile.saved"
	changed.emit(_name.value)
