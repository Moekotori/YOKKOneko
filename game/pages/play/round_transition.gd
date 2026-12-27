extends RefCounted
## Only overlap the frozen count-in. Never wait for a tween to start the clock.
const PageTurn := preload("res://components/transitions/page_turn.gd")

static func change(page: Control, previous: String, state: String, motion: bool, countdown_ms := 0.0) -> void:
	match state:
		"playing", "replay_paused":
			if motion and countdown_ms >= 180.0:
				PageTurn.dissolve(page, true, 0.0, minf(0.16, countdown_ms * 0.00022))
			else:
				PageTurn.finish(page)
		"loading":
			# The bridge stops the driver before preparing a pause, score or retry.
			# Bridge that short gap without retaining the field or delaying a restart.
			if previous in ["playing", "replay_paused", "results", "error"]:
				PageTurn.dissolve(page, motion, 0.12)
			elif previous == "leaving":
				# The picker is already moving underneath the incoming field.
				PageTurn.finish(page)
		"paused":
			PageTurn.dissolve(page, motion, 0.0, 0.205)
		"select":
			PageTurn.back(page, motion)

static func to_results(page: Control, motion: bool, failed: bool) -> void:
	# Keep the last lanes behind the cause while it appears. Reuse the frame
	# already captured during loading, even if the audio driver has stopped.
	PageTurn.dissolve(page, motion, 0.0, 0.48 if failed else 0.135)
