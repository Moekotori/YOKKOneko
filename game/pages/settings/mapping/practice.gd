extends ColorRect

signal closed
const Profile := preload("res://app/shortcuts.gd")
var _profile: Profile
var _lesson := 0
@onready var _model := $Mapping

func _ready() -> void:
	for button: Button in %Lessons.get_children():
		button.pressed.connect(_begin.bind(button.get_index()))
	%Hints.toggled.connect(func(on: bool) -> void:
		%Hints.text = "mapping.hide" if on else "mapping.hints"
		%Lanes.show_keys(on)
	)
	%Restart.pressed.connect(func() -> void: _begin(_lesson))
	%Review.pressed.connect(func() -> void:
		_model.Review()
		_refresh()
	)
	%Close.pressed.connect(_close)
	if is_visible_in_tree():
		open(Profile.new())

func open(profile: Profile) -> void:
	_profile = profile
	var keys := profile.lanes(7, true)
	var captions := PackedStringArray()
	for i in 7:
		captions.append(profile.lane_caption(7, i, keys[i], true))
	%Lanes.captions = captions
	_begin(0)
	show()

func _begin(index: int) -> void:
	_lesson = index
	for button: Button in %Lessons.get_children():
		button.theme_type_variation = &"Primary" if button.get_index() == index else &"Link"
	_model.Begin(index, _profile.lanes(7, true), _profile.center_alt(7), _profile.additional(7, true))
	_refresh()

func _refresh() -> void:
	var done: bool = _model.Completed == _model.Total
	%Progress.max_value = _model.Total
	%Progress.value = _model.Completed
	%Count.text = "%d / %d" % [_model.Completed, _model.Total]
	%Record.display("mapping.record", [_model.FirstTry, _model.Streak])
	%Review.visible = done and _model.Missed > 0
	%Lanes.present(_model.Prompt(0), _model.Prompt(1), _model.Prompt(2), _model.Held, _model.Wrong)
	%Feedback.theme_type_variation = &"Warning" if _model.Wrong else &"Caption"
	if done:
		%Feedback.display("mapping.done", [_model.FirstTry, _model.Total])
	elif _model.Wrong:
		%Feedback.display("mapping.retry" if _model.Incomplete else "mapping.extra")
	elif _model.ReadyToRelease:
		%Feedback.display("mapping.release")
	else:
		%Feedback.display("mapping.guide")

func _input(event: InputEvent) -> void:
	if not is_visible_in_tree() or not _profile:
		return
	var target := -1
	if event is InputEventKey:
		if event.keycode == KEY_ESCAPE and event.pressed and not event.echo:
			get_viewport().set_input_as_handled()
			_close()
			return
	elif event is InputEventScreenTouch or event is InputEventMouseButton:
		if event.device == InputEvent.DEVICE_ID_EMULATION:
			return
		target = %Lanes.lane_at(event.position)
		if event.pressed and target < 0:
			return
	else:
		return
	if _model.Handle(event, target):
		get_viewport().set_input_as_handled()
		_refresh()

func _notification(what: int) -> void:
	if what == NOTIFICATION_WM_WINDOW_FOCUS_OUT and _profile:
		_model.Release()
		_refresh()

func _close() -> void:
	hide()
	closed.emit()
