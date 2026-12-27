extends AnimationPlayer
## Menu sequences are visual only. Interrupting one never defers an action.
func _ready() -> void:
	get_parent().hidden.connect(finish)

func reveal(enabled: bool, sequence := &"reveal") -> void:
	play(sequence)
	seek(0.0 if enabled else current_animation_length, true)
	if not enabled:
		pause()

func finish() -> void:
	if is_playing():
		seek(current_animation_length, true)
		pause()
