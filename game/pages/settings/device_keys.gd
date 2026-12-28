extends VBoxContainer
## Learn an extra HID and MIDI binding per lane without changing keyboard keys.
signal edited
signal detected(kind: String)
const Profile := preload("res://app/shortcuts.gd")
var draft := Profile.Devices.blank(Profile.DEFAULTS, Profile.BANKS + Profile.ROUND)
var kind := "hid"
var target := ""
var index := 0
var _caps := {}
var _held := {}
var _axis := -1
var _bound_caps := {}
var motion_enabled: bool:
	set(value): %Chain.motion_enabled = value

func _ready() -> void:
	for id: String in Profile.STANDARD:
		var row := HBoxContainer.new()
		row.size_flags_vertical = SIZE_EXPAND_FILL
		row.add_theme_constant_override("separation", 9)
		%Banks.add_child(row)
		var title := Label.new()
		title.text = id if id.ends_with("K") else "keys." + id
		title.theme_type_variation = &"SectionTitle"
		title.custom_minimum_size.x = 140
		row.add_child(title)
		for i in Profile.DEFAULTS[id].size():
			_add_cap(row, id, i)
		if id == "scratch":
			var help := Label.new()
			help.theme_type_variation = &"Caption"
			help.size_flags_horizontal = SIZE_EXPAND_FILL
			help.text = "keys.device_scratch"
			help.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
			row.add_child(help)
	%Mania.setup(_add_cap)
	%Mania.switched.connect(cancel)
	for id: String in Profile.ROUND:
		var col := VBoxContainer.new()
		col.size_flags_horizontal = SIZE_EXPAND_FILL
		%Actions.add_child(col)
		var label := Label.new()
		label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		label.text = "keys." + id
		label.theme_type_variation = &"Caption"
		col.add_child(label)
		_add_cap(col, id, 0)
	%Hid.pressed.connect(select.bind("hid"))
	%Midi.pressed.connect(select.bind("midi"))
	%Midi.disabled = not $Controllers.SupportsMidi()
	if %Midi.disabled:
		%Midi.tooltip_text = tr("keys.midi_desktop")
	%Refresh.pressed.connect($Controllers.Refresh)
	%Clear.pressed.connect(clear_slot)
	$Controllers.PortsChanged.connect(_inventory)
	$Controllers.Observed.connect(_observe)
	$Controllers.Interrupted.connect(func() -> void:
		_held.clear()
		cancel()
		%Monitor.text = tr("keys.signal_lost")
	)
	visibility_changed.connect(_visibility)
	_visibility()

func _name_of(id: String) -> String:
	return id if id.ends_with("K") else tr("keys." + id)

func _notification(what: int) -> void:
	if not is_node_ready() or not is_visible_in_tree():
		return
	if what == NOTIFICATION_APPLICATION_FOCUS_OUT:
		_held.clear()
		cancel()
	elif what == NOTIFICATION_TRANSLATION_CHANGED:
		_inventory()
		edited.emit()

func _add_cap(row: Container, id: String, i: int) -> void:
	var button := Button.new()
	button.custom_minimum_size = Vector2(110 if id == "scratch" else 0, 45)
	if id != "scratch":
		button.size_flags_horizontal = SIZE_EXPAND_FILL
	button.mouse_default_cursor_shape = CURSOR_POINTING_HAND
	button.auto_translate_mode = AUTO_TRANSLATE_MODE_DISABLED
	button.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	button.pressed.connect(capture.bind(id, i))
	row.add_child(button)
	if not _caps.has(id):
		_caps[id] = []
	_caps[id].append(button)

func _visibility() -> void:
	if not is_inside_tree():
		return
	_held.clear()
	target = ""
	listen(is_visible_in_tree())
	if is_visible_in_tree():
		%Monitor.text = "keys.test"
		%Monitor.tooltip_text = ""
		_display()

func listen(enabled: bool) -> void:
	$Controllers.Learn(enabled)

func _inventory() -> void:
	%Inventory.text = tr("keys.connected") % [$Controllers.PadCount(), $Controllers.MidiCount()]
	if $Controllers.Unavailable():
		%Inventory.text += tr("keys.unavailable") % $Controllers.Unavailable()
	if %Midi.disabled:
		%Inventory.text = tr("keys.midi_desktop")
	%Inventory.mouse_filter = MOUSE_FILTER_PASS
	%Inventory.tooltip_text = $Controllers.Inventory()
	_display()

func select(layer: String) -> void:
	kind = layer
	cancel()

func capture(id: String, i: int) -> void:
	%Mania.select(id)
	target = "" if target == id and index == i else id
	index = i
	_display()
	edited.emit()

func cancel() -> void:
	target = ""
	_display()
	edited.emit()

func clear_slot() -> void:
	if target:
		draft[kind][target][index] = ""
		cancel()

func reset() -> void:
	draft = Profile.Devices.blank(Profile.DEFAULTS, Profile.BANKS + Profile.ROUND)
	cancel()

func _observe(token: String, midi: bool, down: bool) -> void:
	var layer := "midi" if midi else "hid"
	if not is_visible_in_tree():
		if down:
			detected.emit(layer)
		if not is_visible_in_tree():
			return
	if down:
		_held[token] = true
		%Monitor.text = $Controllers.Describe(token)
		%Monitor.tooltip_text = %Monitor.text
		if target and kind == layer:
			assign(token)
			return
	else:
		_held.erase(token)
	if layer == kind and _bound_caps.has(token):
		for cap: Button in _bound_caps[token]:
			cap.theme_type_variation = &"KeyWaiting" if down else cap.get_meta("rest")

func assign(token: String) -> void:
	var row: Array = draft[kind][target]
	var other := row.find(token)
	if other >= 0:
		row[other] = row[index]
	row[index] = token
	if %Chain.button_pressed and index + 1 < row.size() and not problem(_axis):
		index += 1
	else:
		target = ""
	_display()
	edited.emit()

func problem(axis: int) -> String:
	if _axis != axis:
		_axis = axis
		_display()
	for layer: String in Profile.Devices.TYPES:
		var id := Profile.device_problem(draft[layer], axis)
		if id:
			var message := "keys.axis_conflict" if Profile.Devices.axis_conflict(draft[layer], axis, Profile.ROUND) else "keys.device_conflict"
			return tr(message) % [layer.to_upper(), _name_of(id)]
	return ""

func hint() -> String:
	if target:
		return tr("keys.device_capture") % [kind.to_upper(), _name_of(target), index + 1]
	return tr("keys.midi_help" if kind == "midi" else "keys.hid_help")

func _display() -> void:
	_bound_caps.clear()
	%Hid.theme_type_variation = &"Primary" if kind == "hid" else &"Link"
	%Midi.theme_type_variation = &"Primary" if kind == "midi" else &"Link"
	%Clear.disabled = not target or not draft[kind][target][index]
	var conflict := Profile.device_problem(draft[kind], _axis)
	for id: String in _caps:
		for i in _caps[id].size():
			var cap: Button = _caps[id][i]
			var token: String = draft[kind][id][i]
			var waiting: bool = target == id and i == index
			cap.text = "…" if waiting else $Controllers.Caption(token)
			cap.add_theme_font_size_override("font_size", 16 if kind == "midi" else 18)
			cap.tooltip_text = $Controllers.Describe(token)
			cap.accessibility_name = "%s %d  %s" % [_name_of(id), i + 1, cap.tooltip_text]
			if waiting:
				cap.theme_type_variation = &"KeyWaiting"
			elif conflict == id and token:
				cap.theme_type_variation = &"KeyConflict"
			elif token:
				cap.theme_type_variation = &"KeyChanged"
			elif id == "scratch" or id == "dp_left" and i == 0 or id == "dp_right" and i == 7:
				cap.theme_type_variation = &"ScratchKey"
			else:
				cap.theme_type_variation = &"KeyCap"
			if token:
				if not _bound_caps.has(token):
					_bound_caps[token] = []
				_bound_caps[token].append(cap)
				cap.set_meta("rest", cap.theme_type_variation)
				if _held.has(token):
					cap.theme_type_variation = &"KeyWaiting"
