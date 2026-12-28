extends Label
## Count completed engine draws. This view never controls the rate it measures.

const SAMPLE_US := 200_000
const SPIKE_US := 20_000
var _target := 0
var _start := 0
var _last := 0
var _draws := 0
var _longest := 0

func _ready() -> void:
	set_process(false)

func set_enabled(enabled: bool) -> void:
	if enabled == is_processing():
		return
	set_process(enabled)
	_reset()

func set_target(fps: int) -> void:
	_target = fps
	_reset()

func _reset() -> void:
	hide()
	_last = 0
	_longest = 0

func _process(_delta: float) -> void:
	var now := Time.get_ticks_usec()
	if _last == 0 or now - _last > 10_000_000:
		_start = now
		_last = now
		_draws = Engine.get_frames_drawn()
		_longest = 0
		return
	_longest = maxi(_longest, now - _last)
	_last = now
	var elapsed := now - _start
	if elapsed < SAMPLE_US:
		return
	var draws := Engine.get_frames_drawn()
	var count := draws - _draws
	if count > 0:
		_present(count * 1_000_000.0 / elapsed, _longest)
	else:
		hide()
	_start = now
	_draws = draws
	_longest = 0

func _present(fps: float, peak_us: int) -> void:
	var spike := peak_us >= SPIKE_US and (_target == 0 or peak_us * _target > 1_500_000)
	var timing := "MAX %.1f ms" % (peak_us / 1000.0) if spike else "%.2f ms" % (1000.0 / fps)
	text = "%d FPS  ·  %s" % [roundi(fps), timing]
	if spike or fps < _target * 0.5:
		self_modulate = Color("ffb3a4e6")
	elif fps < _target * 0.8:
		self_modulate = Color("ffe0a6d9")
	else:
		self_modulate = Color("e1ecfbd1")
	show()
