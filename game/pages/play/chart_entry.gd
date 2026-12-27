extends RefCounted
## Only the first field after a song choice gets an entrance. The bridge can
## report loading twice, once for the chart and once for the audio stream.

var _picker: Control
var _field: Control
var _waiting := false
var _arrival: Tween

func _init(picker: Control, field: Control) -> void:
	_picker = picker
	_field = field

func start() -> void:
	if not _picker.is_visible_in_tree():
		return
	_waiting = true
	_picker.launch()

func change(state: String, motion: bool) -> void:
	if _waiting and motion and state == "loading":
		return
	var entering := _waiting and motion and state == "playing"
	_waiting = false
	if not entering:
		_picker.hide()
		if _arrival:
			_arrival.kill()
			_arrival = null
			_field.modulate.a = 1.0
		return
	# Keep the moving song card behind the lanes, including off-centre skins.
	if _picker.visible:
		_field.z_index = 1
		_picker.hidden.connect(_lower_field, CONNECT_ONE_SHOT)
	# The field is active at its final position from the first frame.
	_field.modulate.a = 0.18
	_arrival = _field.create_tween().set_trans(Tween.TRANS_SINE).set_ease(Tween.EASE_OUT)
	_arrival.tween_property(_field, "modulate:a", 1.0, 0.19)

func _lower_field() -> void:
	_field.z_index = 0
