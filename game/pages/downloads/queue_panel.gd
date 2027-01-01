extends PopupPanel
## The list only exists while the panel is open. Progress ticks never rebuild it.
signal remove(key: String)
signal retry(key: String)
signal clear_all
const Row := preload("res://pages/downloads/queue_row.tscn")
const UI := preload("res://pages/song_select/palette.gd")
var _active_row: Node

func _ready() -> void:
	var surface := UI.panel(Color("211f30"), 16, Color("eedcff35"), 1)
	surface.set_content_margin_all(24)
	add_theme_stylebox_override("panel", surface)
	%Close.pressed.connect(hide)
	%Clear.pressed.connect(clear_all.emit)
	popup_hide.connect(_reset)

func open(jobs: Array, full: bool, covers: Dictionary) -> void:
	refresh(jobs, covers)
	%Full.visible = full
	var height := 111 + 113 * mini(6, jobs.size()) + (40 if full else 0)
	if jobs.any(func(job: Dictionary) -> bool: return not job.problem.is_empty()):
		height += 60 # Leave room for the first recovery message to wrap.
	popup_centered(Vector2i(816, height))
	%Close.grab_focus(true)

func progress(message: String, value: float, indeterminate: bool, speed: String) -> void:
	if _active_row:
		_active_row.progress(message, value, indeterminate, speed)

func _reset() -> void:
	_active_row = null
	for row in %Rows.get_children():
		%Rows.remove_child(row)
		row.queue_free()

func refresh(jobs: Array, covers: Dictionary) -> void:
	if jobs.is_empty():
		hide()
		return
	%Full.hide()
	%Clear.visible = jobs.size() > 1
	%Total.text = str(jobs.size())
	_active_row = null
	# Keep focus on the same package as earlier downloads finish.
	var pending := {}
	for row in %Rows.get_children():
		pending[row.key] = row
	for i in jobs.size():
		var job: Dictionary = jobs[i]
		var row: Control = pending.get(job.key)
		if row == null:
			row = Row.instantiate()
			%Rows.add_child(row)
			row.remove.connect(remove.emit)
			row.retry.connect(retry.emit)
		pending.erase(job.key)
		if row.get_index() != i:
			%Rows.move_child(row, i)
		row.present(job, i + 1, covers.get(job.key))
		if i == 0 and job.problem.is_empty() and not job.canceling:
			_active_row = row
	for row in pending.values():
		%Rows.remove_child(row)
		row.queue_free()
	if visible and not gui_get_focus_owner():
		%Close.grab_focus(true)
