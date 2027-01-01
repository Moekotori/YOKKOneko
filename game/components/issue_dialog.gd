extends AcceptDialog
## Batch imports can have more errors than fit on one screen. Keep the source
## reasons while the report is open so switching languages needs no new scan.

const IssueText := preload("res://components/issue_text.gd")
var _reasons: PackedStringArray

func set_reasons(reasons: PackedStringArray) -> void:
	_reasons = reasons
	if reasons.is_empty():
		hide()
		$Report.clear()
		return
	size.y = clampi(116 + 90 * reasons.size(), 206, 548)
	if visible:
		_refresh()

func _ready() -> void:
	about_to_popup.connect(_refresh)

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready() and visible:
		_refresh()

func _refresh() -> void:
	$Report.text = IssueText.lines(_reasons, "\n\n")
