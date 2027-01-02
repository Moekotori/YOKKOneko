extends SceneTree
## Read-only. Run against a copy of the installed skin library.
var _errors := 0
var _layouts := 0
var _digits := 0
var _items: Array = []

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, label: String) -> void:
	if not ok:
		push_error(label)
		_errors += 1

func _layout(field: Control, label: String, size: Vector2) -> void:
	field.size = size
	field.SetHudLayout({}, "", "")
	var screen := Rect2(Vector2.ZERO, size).grow(.01)
	var score: Rect2 = field.HudBounds("Score")
	var accuracy: Rect2 = field.HudBounds("Accuracy")
	var clock: Rect2 = field.HudBounds("Progress")
	var rivals: Rect2 = field.HudBounds("Difference")
	var stage: Rect2 = field.HudBounds("PlayArea")
	var rail: Rect2 = field.HudBounds("HitError")
	var test := "%s %s" % [label, size]
	_check(screen.encloses(stage) and screen.encloses(score) and screen.encloses(accuracy), test + " bounds")
	_check(score.end.y <= accuracy.position.y + .01, test + " overlapping counters")
	_check(field.HudUsesArtwork("Progress") and not field.get_node("Progress").visible
		and screen.encloses(clock) and is_equal_approx(clock.size.x, clock.size.y)
		and not clock.intersects(score) and not clock.intersects(accuracy), test + " clock clearance")
	_check(screen.encloses(rail) and not rail.intersects(rivals), test + " timing bar")
	if maxf(stage.position.x, size.x - stage.end.x) > rivals.size.x + 32:
		_check(not rivals.intersects(stage), test + " rivals over lanes")
	field.SetHudLayout({"Difference": {"center": Vector2(.5, .45)}}, "", "")
	_check(field.HudBounds("Difference").get_center().is_equal_approx(size * Vector2(.5, .45)),
		test + " manual placement")
	field.SetHudLayout({}, "", "")
	_check(field.HudBounds("Difference").is_equal_approx(rivals), test + " restore")
	_layouts += 1

func _run() -> void:
	root.size = Vector2i(2560, 1440)
	var library := load("res://app/SkinLibrary.cs").new() as Node
	library.Preview = load("res://gameplay/skins/SkinField.cs").new()
	library.add_child(library.Preview)
	root.add_child(library)
	var editor := load("res://pages/play/hud/editor.tscn").instantiate() as Control
	editor.hide()
	root.add_child(editor)
	var field: Control = editor.get_node("%Field")
	var model := load("res://bridge/HudSkins.cs").new() as Node
	editor.add_child(model)
	model.Bind(library, field, null)
	model.Listed.connect(func(items: Array, _selected: String) -> void: _items = items)
	model.ShowSkin(4, "")
	await model.Presented
	var labels := PackedInt32Array([65, 83, 68, 70, 74, 75, 76])
	for keys: int in [4, 7]:
		var count := 0
		field.Setup(labels.slice(0, keys), 100, 0)
		for info: Dictionary in _items:
			if info.format != "osu!mania" or keys not in info.keys:
				continue
			var label := "%dK %s" % [keys, info.name]
			model.ShowSkin(keys, info.id)
			var result: Array = await model.Presented
			_check(not result[2] and field.HudSkinId() == info.id, label + " loading")
			for size: Vector2 in [Vector2(2560, 1440), Vector2(1920, 1440), Vector2(2520, 1080)]:
				_layout(field, label, size)
			if field.HudUsesArtwork("Accuracy"):
				_digits += 1
			count += 1
		print("osu!mania %dK, %d skins" % [keys, count])
	editor.queue_free()
	library.queue_free()
	await process_frame
	print("%d layouts, %d skin accuracy counters, %d errors" % [_layouts, _digits, _errors])
	quit(int(_errors != 0 or _layouts == 0))
