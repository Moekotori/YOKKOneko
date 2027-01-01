extends Node
## Stand in for the home menu without touching the player's preferences.
const PlayOptions := preload("res://app/play_options.gd")
var drawer: Control
var _prefs := {"gain": 0.55, "muted": false, "motion": true}
var _mascot := true
var _size := 0.68

func bind(page: Control, mods: Control, judgement: Control) -> void:
	drawer = load("res://pages/settings/drawer.tscn").instantiate()
	drawer.hide()
	drawer.preview = true
	drawer.shortcuts = page.shortcuts
	add_child(drawer)
	page.popups.bind_visuals(drawer.visuals)
	PlayOptions.bind_mixer(page, drawer.tuning)
	page.level_changed.connect(_level)
	page.motion_changed.connect(_motion)
	drawer.level_changed.connect(_level.bind(false))
	drawer.level_reset_requested.connect(func(): _level(0.55, _prefs.muted))
	drawer.mute_requested.connect(func(): _level(_prefs.gain, not _prefs.muted))
	drawer.motion_changed.connect(_motion)
	drawer.mascot_changed.connect(func(value: bool): _mascot = value)
	drawer.size_requested.connect(func(value: float): _size = value)
	page.fullscreen_requested.connect(drawer.display.toggle_fullscreen)
	PlayOptions.bind_settings(page, drawer, judgement, _open, func():
		_prefs.pause_on_focus_loss = drawer.tuning.pause_on_focus_loss
		page.configure(_prefs)
		page.bind_keys(drawer.shortcuts)
		page.speed.bind_keys(drawer.shortcuts)
		mods.shortcuts = drawer.shortcuts
	)

func _open() -> void:
	drawer.open(_prefs.gain, _prefs.muted, _prefs.motion, _mascot, _size, 0.68, 0.55)

func _level(gain: float, muted: bool) -> void:
	_prefs.gain = gain
	_prefs.muted = muted
	if drawer.visible:
		drawer.set_level(gain, muted)

func _motion(enabled: bool) -> void:
	_prefs.motion = enabled
