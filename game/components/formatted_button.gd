extends Button
## Update the caption without replacing the button, its focus or its signals.
var _message := ""
var _values: Array = []

func display(message: String, values: Array) -> void:
	_message = message
	_values = values
	text = tr(message) % values

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and _message:
		text = tr(_message) % _values
