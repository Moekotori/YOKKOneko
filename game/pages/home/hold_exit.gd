extends ProgressBar
signal exit_requested
## Only arm this gesture from the home page. Losing focus cancels it.
func _ready() -> void:
	hide()
	set_process(false)

func arm() -> void:
	value = 0
	show()
	set_process(true)

func cancel() -> void:
	hide()
	set_process(false)

func _process(delta: float) -> void:
	if not Input.is_key_pressed(KEY_ESCAPE) or not get_window().has_focus():
		cancel()
		return
	value += delta
	if value >= max_value:
		cancel()
		exit_requested.emit()
