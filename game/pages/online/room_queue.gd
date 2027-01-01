extends RefCounted

const UI := preload("res://pages/song_select/palette.gd")

static func present(view: Control, data: Dictionary, host: bool, command: Callable) -> void:
	if not data.queue.is_empty():
		var line: HBoxContainer = view.row()
		view.label(line, "queue.title", Color("74deef"))
		if host:
			view.button(line, "queue.drop", command.bind("drop"))
			view.button(line, "queue.next", command.bind("next"), true)
		for item: Dictionary in data.queue:
			_song_row(view, item)
	if not data.history.is_empty():
		view.label(view.row(), "queue.history", Color("74deef"))
		for item: Dictionary in data.history:
			_song_row(view, item)

static func _song_row(view: Control, item: Dictionary) -> void:
	var label: Label = view.label(view.row(), "%s    ·    %s    ·    %s" % [item.title, item.rules, item.by], UI.MUTED, 18)
	label.tooltip_text = label.text
