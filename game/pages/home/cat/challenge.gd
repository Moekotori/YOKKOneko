@abstract
extends Node2D
## One question on the headset card. Echo owns retries, progress and dismissal.
signal prompt_changed(message: String)

@abstract func begin(round_number: int, motion: bool) -> void
@abstract func check(side: int) -> bool

func stop() -> void:
	pass
