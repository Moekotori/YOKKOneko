extends "res://pages/song_select/bar_button.gd"
## Keep the matched count on the download toggle when switching shelves.

func set_count(count: int) -> void:
	accessibility_description = str(count)
	_refresh_label()

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready():
		_refresh_label()

func _refresh_label() -> void:
	set_caption(tr("download.get") + "   " + accessibility_description)

func _draw() -> void:
	super._draw()
	if button_pressed:
		draw_rect(Rect2(24, size.y - 2, size.x - 48, 2), ACCENT)
