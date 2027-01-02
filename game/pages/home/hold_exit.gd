extends ProgressBar
signal exit_requested

var _pressed_at_usec: int

## Only arm this gesture from the home page. Losing focus cancels it.
func _ready() -> void:
	hide()
	set_process(false)

func arm() -> void:
	_pressed_at_usec = Time.get_ticks_usec()
	value = 0
	show()
	set_process(true)

func cancel() -> void:
	hide()
	set_process(false)

func _process(_delta: float) -> void:
	if not Input.is_key_pressed(KEY_ESCAPE) or not get_window().has_focus():
		cancel()
		return
	var elapsed := (Time.get_ticks_usec() - _pressed_at_usec) / 1_000_000.0
	value = elapsed
	if elapsed >= max_value:
		cancel()
		exit_requested.emit()
