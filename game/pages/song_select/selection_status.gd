extends "res://components/issue_label.gd"
## Share the existing status line. A temporary import notice must never clear a catalog error.
var _catalog_message := ""
var _catalog_fields: Array = []
@onready var _arrival := preload("res://components/motion/reveal.gd").new(self)

func _ready() -> void:
	$Dismiss.timeout.connect(_restore)
	hidden.connect(func() -> void:
		if not $Dismiss.is_stopped():
			_restore()
	)

func present(message: String, fields: Array = []) -> void:
	_catalog_message = message
	_catalog_fields = fields
	if $Dismiss.is_stopped() or message not in ["", "select.star_progress"]:
		_restore()

func notice(message: String, fields: Array) -> void:
	if visible and mouse_filter != MOUSE_FILTER_IGNORE:
		return
	_show_line(message, fields)
	$Dismiss.start()

func _restore() -> void:
	$Dismiss.stop()
	_show_line(_catalog_message, _catalog_fields)

func _show_line(message: String, fields: Array) -> void:
	var entering := not visible
	display(message, fields)
	visible = message != ""
	if entering and visible:
		_arrival.play(0.24, 0.14)
