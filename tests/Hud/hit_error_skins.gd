extends SceneTree
## Read-only sweep of the local skin library, including the bundled stages.
## The editor previews each compatible layout without applying the draft.
const Tuning := preload("res://app/play_tuning.gd")
const Shortcuts := preload("res://app/shortcuts.gd")
const Visuals := preload("res://app/play_visuals.gd")
const CASES := [
	{},
	{"HitError": {"show_ms": true}},
	{"PlayArea": {"scale": 70, "width": 95, "center": Vector2(.34, .42)}},
	{"PlayArea": {"scale": 135, "width": 130, "center": Vector2(.68, .43)}, "HitError": {"show_ms": true}},
	{"PlayArea": {"scale": 170, "width": 170, "center": Vector2(.5, .5)}, "HitError": {"scale": 150}},
	{"PlayArea": {"scale": 80, "width": 70, "center": Vector2(.21, .55)}, "HitError": {"scale": 80}},
	{"Clock": {"visible": true, "center": Vector2(.5, .96)}},
	{"PlayArea": {"scale": 70}, "HitError": {"center": Vector2(.4, .5), "scale": 75}}
]
const WIDGETS := ["Progress", "Health", "Score", "Accuracy", "Combo", "Rating", "Ceiling", "Difference", "Clock"]
var _chooser: Control
var _field: Control
var _errors := 0
var _total := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, label: String) -> void:
	if not ok:
		_errors += 1
		push_error(label)

func _settle() -> void:
	while _chooser.busy:
		await process_frame
	await process_frame

func _exercise(name: String) -> void:
	var initial := _field.size
	for viewport: Vector2 in [initial, Vector2(1920, 1440), Vector2(2520, 1080)]:
		_field.size = viewport
		_check_layouts("%s %dx%d" % [name, viewport.x, viewport.y])
	_field.size = initial

func _check_layouts(name: String) -> void:
	var screen := Rect2(Vector2.ZERO, _field.size).grow(.01)
	var reading: Label = _field.get_node("HitError/Latest")
	_field.SetHudLayout({}, "", "")
	var original: Rect2 = _field.HudBounds("HitError")
	for index in CASES.size():
		var settings: Dictionary = CASES[index]
		_field.SetHudLayout(settings, "", "")
		var rail: Rect2 = _field.HudBounds("HitError")
		var item: Dictionary = settings.get("HitError", {})
		var label := "%s case %d" % [name, index]
		_check(rail.has_area() and screen.encloses(rail), label + " outside screen")
		_check(reading.visible == item.get("show_ms", false), label + " reading")
		if item.has("center"):
			_check(rail.get_center().is_equal_approx(_field.size * item.center), label + " manual placement")
		else:
			for widget: String in WIDGETS:
				if settings.get(widget, {}).get("visible", _field.HudDefaultVisible(widget)):
					_check(not rail.intersects(_field.HudBounds(widget)), label + " intersects " + widget)
		_total += 1
	_field.SetHudLayout({}, "", "")
	_check(_field.HudBounds("HitError").is_equal_approx(original), name + " drift after reset")

func _run() -> void:
	root.size = Vector2i(2560, 1440)
	var library := load("res://app/SkinLibrary.cs").new() as Node
	library.Preview = load("res://gameplay/skins/SkinField.cs").new()
	library.add_child(library.Preview)
	root.add_child(library)
	var editor := load("res://pages/play/hud/editor.tscn").instantiate() as Control
	editor.hide()
	root.add_child(editor)
	_field = editor.get_node("%Field")
	_chooser = editor.get_node("%SkinChooser")
	editor.open(Tuning.new(false), Shortcuts.new(), Visuals.new(), false, {}, null, library)
	await _settle()
	for keys: int in Shortcuts.WIDTHS:
		editor._other_keys = keys
		editor._switch(keys if keys in [4, 7] else 0)
		await _settle()
		var choices: Array = [{"id": "", "name": "YOKKO Neko"}] + _chooser._items
		for info: Dictionary in choices:
			_chooser._choose(info.id)
			await _settle()
			var label := "%dK %s" % [keys, info.name]
			_check(not _chooser._failed and _field.HudSkinId() == info.id, label + " failed to load")
			_exercise(label)
		print("HUD timing bar %dK: %d skins" % [keys, choices.size()])
	editor.queue_free()
	library.queue_free()
	await process_frame
	print("HUD timing bar: %d layouts, %d errors" % [_total, _errors])
	quit(int(_errors != 0))
