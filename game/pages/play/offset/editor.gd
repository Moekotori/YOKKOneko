extends Control
## Signed millisecond entry, pointer scale and repeatable step buttons.

signal selected(key: String)
signal adjusted(ms: int)
signal validity_changed(valid: bool)

const Scope := preload("res://pages/play/offset/scope.gd")
const Ruler := preload("res://pages/play/offset/ruler.gd")
@export var zoom_in: Texture2D
var entry: LineEdit
var ruler: Ruler
var _rows: Dictionary
@onready var zoom_out: Texture2D = $Zoom.icon
var _limits: Array
var _ms := 0
var _valid := true
var _held: Button
var _delta := 0

func _ready() -> void:
	for button: Button in [$Earlier, $Less, $More, $Later]:
		button.button_down.connect(_start_step.bind(button))
		button.button_up.connect(_stop_step)
		button.mouse_exited.connect(_stop_step)
	$Repeat.timeout.connect(_repeat)
	visibility_changed.connect(_stop_step)
	$Zoom.pressed.connect(_zoom)

func bind(rows: Dictionary) -> void:
	_rows = rows
	entry = rows.song.entry
	ruler = rows.song.ruler
	for key: String in rows:
		var row: Scope = rows[key]
		row.configure(key)
		row.selected.connect(_select.bind(key))
		row.stepped.connect(func(ms: int) -> void:
			if row.ruler == ruler:
				_set_ms(ms)
		)
		row.typed.connect(func() -> void:
			if row.entry == entry:
				_read_entry()
		)
		row.committed.connect(func() -> void:
			if row.entry == entry:
				commit()
		)
		row.entry.text_submitted.connect(func(_text: String) -> void:
			if _valid and row.entry == entry:
				entry.release_focus()
		)

func _select(key: String) -> void:
	if ruler != _rows[key].ruler:
		selected.emit(key)

func edit(key: String, draft: Dictionary, limits: Dictionary) -> void:
	_stop_step()
	_limits = limits[key]
	entry = _rows[key].entry
	ruler = _rows[key].ruler
	for id: String in _rows:
		_rows[id].display(draft[id], limits[id], key == id)
	for button: Button in [$Earlier, $Less]:
		button.tooltip_text = "offset.visual_earlier" if key == "visual" else "offset.earlier"
	for button: Button in [$More, $Later]:
		button.tooltip_text = "offset.visual_later" if key == "visual" else "offset.later"
	$Zoom.set_pressed_no_signal(false)
	_set_ms(draft[key], false)

func _zoom() -> void:
	ruler.frame(_ms, _limits, $Zoom.button_pressed)
	_zoom_caption()

func _zoom_caption() -> void:
	$Zoom.text = "offset.fine" if $Zoom.button_pressed else "offset.wide"
	$Zoom.icon = zoom_in if $Zoom.button_pressed else zoom_out

func _start_step(button: Button) -> void:
	_held = button
	_delta = button.text.to_int()
	nudge(_delta)
	if not button.disabled:
		$Repeat.start(0.38)

func _stop_step() -> void:
	$Repeat.stop()
	_held = null

func _repeat() -> void:
	if not _held or _held.disabled or not _held.is_pressed() or not get_window().has_focus():
		_stop_step()
		return
	nudge(_delta)
	$Repeat.start(0.065)

func nudge(delta: int) -> void:
	if entry.has_focus():
		entry.release_focus()
	_set_ms(_ms + delta)

func _set_ms(ms: int, notify := true, typing := false) -> void:
	_ms = clampi(ms, _limits[0], _limits[1])
	_validity(true)
	if _ms < ruler.min_value or _ms > ruler.max_value:
		ruler.frame(_ms, _limits, $Zoom.button_pressed)
	ruler.set_value_no_signal(_ms)
	ruler.queue_redraw()
	_zoom_caption()
	$Earlier.disabled = _ms == _limits[0]
	$Less.disabled = $Earlier.disabled
	$More.disabled = _ms == _limits[1]
	$Later.disabled = $More.disabled
	if not typing:
		_normalize()
	entry.add_theme_color_override("font_color", Ruler.ACCENT)
	if notify:
		adjusted.emit(_ms)

func _normalize() -> void:
	if _valid:
		entry.text = "%+d" % _ms if _ms else "0"

# LineEdit may defer text_changed until after a tab switch or a same-frame Enter.
func commit() -> void:
	if not is_visible_in_tree():
		return
	_read_entry()
	_normalize()

func _read_entry() -> void:
	var typed := entry.text.strip_edges().replace("−", "-").trim_suffix("ms").strip_edges()
	if not typed.is_valid_int() or typed.to_int() < _limits[0] or typed.to_int() > _limits[1]:
		_validity(false)
		return
	if not _valid or typed.to_int() != _ms:
		_set_ms(typed.to_int(), true, true)

func _validity(valid: bool) -> void:
	if _valid == valid:
		return
	_valid = valid
	if not valid:
		entry.add_theme_color_override("font_color", get_theme_color("font_color", "Warning"))
	for row: Scope in _rows.values():
		row.set_blocked(not valid and row.entry != entry)
	validity_changed.emit(valid)

func handle(event: InputEvent) -> bool:
	var direction := 0
	if event is InputEventKey and not entry.has_focus():
		if event.keycode in [KEY_LEFT, KEY_RIGHT]:
			direction = 1 if event.keycode == KEY_RIGHT else -1
	elif event is InputEventMouseButton and event.button_index in [MOUSE_BUTTON_WHEEL_UP, MOUSE_BUTTON_WHEEL_DOWN]:
		var over := get_global_rect().has_point(event.position)
		for key: String in _rows:
			var row: Scope = _rows[key]
			if row.visible and row.get_global_rect().has_point(event.position):
				_select(key)
				if ruler != row.ruler:
					return true
				ruler.grab_focus()
				over = true
				break
		if over:
			direction = 1 if event.button_index == MOUSE_BUTTON_WHEEL_UP else -1
	if direction == 0:
		return false
	nudge(direction * (10 if event.shift_pressed else 1))
	return true
