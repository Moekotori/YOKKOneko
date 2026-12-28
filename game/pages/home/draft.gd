extends GridContainer
## A one-bar sketch for the editor preview. Nothing here is used for judgement.
var _song := 0
var _drafts := [0, 0]

func _ready() -> void:
	columns = 8
	for i in 32:
		var step := Button.new()
		step.custom_minimum_size = Vector2(80, 45)
		step.toggle_mode = true
		step.mouse_default_cursor_shape = Control.CURSOR_POINTING_HAND
		for state in ["normal", "hover", "pressed","hover_pressed"]:
			var style := StyleBoxFlat.new()
			style.set_corner_radius_all(8)
			var base := Color("#373542") if i % 2 == 0 else Color("#302f3e")
			style.bg_color = Color("#ff82aa") if "pressed" in state else (Color("#60475c") if state == "hover" else base)
			step.add_theme_stylebox_override(state, style)
		step.toggled.connect(_toggle.bind(i))
		add_child(step)

func select(song: int) -> void:
	_song = song
	for i in 32:
		get_child(i).set_pressed_no_signal((_drafts[_song] & (1 << i)) != 0)

func _toggle(on: bool, index: int) -> void:
	var mask := 1 << index
	if on:
		_drafts[_song] |= mask
	else:
		_drafts[_song] &= ~mask
