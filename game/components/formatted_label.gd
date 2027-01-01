extends Label
## Keep the format and its values separate so a locale change never has to
## rebuild the surrounding sheet. StringName arguments are translation keys.

const IssueText := preload("res://components/issue_text.gd")
@export var mirror_tooltip := false
var _message := ""
var _values: Array = []
var _after := ""
var _issue := false

func display(message: String, values: Array = [], after := "") -> void:
	_message = message
	_values = values
	_after = after
	_issue = _values.is_empty() and IssueText.dynamic(message)
	if _values.is_empty() and not _after and not _issue:
		_set_line(message)
	else:
		_format()

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and (not _values.is_empty() or _after or _issue):
		_format()

func _format() -> void:
	var fields := _values.duplicate()
	for i in fields.size():
		if fields[i] is StringName:
			fields[i] = tr(fields[i])
		elif fields[i] is IssueText:
			fields[i] = fields[i].text()
	var line := IssueText.render(_message) if _issue else tr(_message)
	if not fields.is_empty():
		line = line % fields
	if _after:
		line += "   ·   " + tr(_after)
	_set_line(line)

func _set_line(line: String) -> void:
	text = line
	if mirror_tooltip:
		tooltip_text = line
