extends RefCounted
## Optional windowed probe for autoplay.gd. Compare the first chord and its
## repeat in one process. Draw intervals include CPU stalls, not scan-out.

const NOTES := """32,192,8000,1,0,0:0:0:0:
112,192,8000,128,0,8410:0:0:0:0:
256,192,8000,128,0,8200:0:0:0:0:
480,192,8000,1,0,0:0:0:0:
32,192,8060,1,0,0:0:0:0:
182,192,8060,1,0,0:0:0:0:
327,192,8120,1,0,0:0:0:0:
480,192,8120,1,0,0:0:0:0:
32,192,8180,1,0,0:0:0:0:
407,192,8180,1,0,0:0:0:0:
182,192,8240,1,0,0:0:0:0:
327,192,8240,1,0,0:0:0:0:
32,192,8300,1,0,0:0:0:0:
480,192,8300,1,0,0:0:0:0:
182,192,8360,1,0,0:0:0:0:
407,192,8360,1,0,0:0:0:0:
256,192,8420,1,0,0:0:0:0:
480,192,8480,1,0,0:0:0:0:
32,192,8540,1,0,0:0:0:0:
327,192,8540,1,0,0:0:0:0:
480,192,9000,1,0,0:0:0:0:
"""

var _last := 0
var _intervals := PackedInt64Array()

func _draw() -> void:
	var now := Time.get_ticks_usec()
	if _last > 0:
		_intervals.push_back(now - _last)
	_last = now

func measure(model: Node, field: Control, controls: Control, wait_for: Callable) -> bool:
	if DisplayServer.get_name() == "headless":
		push_error("The first chord probe needs a graphics window")
		return false
	var tree := field.get_tree()
	var lanes := field.get_node("PlayArea/Lanes") as Control
	Engine.max_fps = 480
	DisplayServer.window_set_vsync_mode(DisplayServer.VSYNC_DISABLED)
	field.ScrollSettings().RestoreScrollSpeed(30)
	for pass_name in ["first", "repeat"]:
		model.ControlReplay("seek", 7750)
		if not await wait_for.call("replay_paused"):
			return false
		model.ControlReplay("toggle", 0.0)
		if not await wait_for.call("playing"):
			return false
		controls.hide()
		await tree.create_timer(.075).timeout
		if model.Position().at >= 8000:
			return false
		_intervals.clear()
		_last = 0
		lanes.draw.connect(_draw)
		await tree.create_timer(.54).timeout
		lanes.draw.disconnect(_draw)
		var n := _intervals.size()
		if n < 2 or model.Position().at <= 8000 or field.get_node("Score").text.to_int() == 0:
			return false
		_intervals.sort()
		print("7K %s %s, %d intervals, P50/P95/P99/max in us: %d %d %d %d" % [
			tree.root.size, pass_name, n, _intervals[n / 2], _intervals[n * 95 / 100],
			_intervals[n * 99 / 100], _intervals[-1]])
		model.ControlReplay("toggle", 0.0)
		if not await wait_for.call("replay_paused"):
			return false
	return true
