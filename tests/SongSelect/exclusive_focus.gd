extends SceneTree
## No hardware. Exercise a paused preview and a selection arriving during focus loss.

class Preview extends Node:
	@warning_ignore("unused_signal")
	signal PatternReady(index: int, lanes: Array, density: PackedByteArray)
	var exclusive := false
	var paused := false
	var opening := false
	var played: Array[int] = []
	var stops := 0
	func ExclusivePreview() -> bool: return exclusive
	func Busy() -> bool: return opening
	func Paused() -> bool: return paused
	func Toggle() -> void: paused = not paused
	func StopPreview() -> void:
		stops += 1
		opening = false
	func Listen(index: int) -> void:
		played.append(index)
		paused = false
	func Duration() -> float: return 25.0
	func Position() -> float: return 1.5
	func RequestPattern(_index: int, _duration: float) -> void: pass
	func ErrorMessage() -> String: return ""

var _errors := 0

func _check(ok: bool, label: String) -> void:
	if not ok:
		push_error(label)
		_errors += 1

func _initialize() -> void:
	_run.call_deferred()

func _run() -> void:
	var bars := preload("res://pages/song_select/bars.tscn").instantiate()
	root.add_child(bars)
	var preview := Preview.new()
	bars.add_child(preview)
	var player := bars.get_node("Footer/Player")
	player.bind(preview)
	player.select(1, 0, 25)
	player.notification(Node.NOTIFICATION_APPLICATION_FOCUS_OUT)
	_check(not preview.paused and preview.stops == 0, "shared previews keep playing")
	player.notification(Node.NOTIFICATION_APPLICATION_FOCUS_IN)
	preview.exclusive = true
	player.notification(Node.NOTIFICATION_APPLICATION_FOCUS_OUT)
	_check(preview.paused and preview.stops == 0, "release active exclusive preview and retain position")
	player.toggle()
	player.notification(Node.NOTIFICATION_APPLICATION_FOCUS_IN)
	_check(preview.paused and preview.played == [1], "focus alone may not reclaim the device")
	player.toggle()
	_check(not preview.paused, "explicit resume")
	preview.opening = true
	player.notification(Node.NOTIFICATION_APPLICATION_FOCUS_OUT)
	player.select(3, 1, 25)
	player.notification(Node.NOTIFICATION_APPLICATION_FOCUS_IN)
	_check(preview.stops == 1 and preview.played == [1], "cancel a pending open and defer background selection")
	player.toggle()
	_check(preview.played == [1, 3], "play latest deferred selection exactly once")
	bars.free()
	print("Exclusive preview focus checks, ", _errors, " errors")
	quit(int(_errors != 0))
