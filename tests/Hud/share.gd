extends SceneTree
const Pack := preload("res://app/hud_pack.gd")
const Profiles := preload("res://app/hud_profiles.gd")
const Draft := preload("res://pages/play/hud/draft.gd")
var errors := 0

func _check(ok: bool, description: String) -> void:
	if not ok:
		push_error(description)
		errors += 1

func _initialize() -> void:
	var path := OS.get_environment("NEKO_ISOLATED_LIBRARY").replace("\\", "/").simplify_path()
	if path.is_empty() or not ProjectSettings.globalize_path("user://").simplify_path().begins_with(path + "/"):
		quit(1)
		return
	var profiles := Profiles.new()
	var draft := Draft.new(profiles, 7, {"Run": false, "Curve": false})
	var image := Image.create(64, 64, false, Image.FORMAT_RGBA8)
	image.fill(Color("febc95"))
	var id := profiles.pictures.import_png(image.save_png_to_buffer())
	var entries := {"PlayArea": {"width": 112}, "Run": {"visible": true, "center": Vector2(.83,.2),
		"color": Color("478eaf")}, "Image": {"visible": true, "image": id},
		"DanMeter_2": {"scale": 90}, "Curve_2": {"metric": 3, "opacity": 76}, "Text": {"visible": true, "template": "{Margin}"}}
	var target := path.path_join("shared.ynhud")
	_check(Pack.write(target, entries), "write profile")
	profiles.release_pictures()
	_check(not FileAccess.file_exists(profiles.pictures.FOLDER + id + ".png"), "undo staged asset")
	var read := Pack.read(target, profiles.pictures)
	_check(read.get("items") == entries and profiles.display(read.get("items", {})).get("Image", {}).has("texture"),
		"fully portable layout and image")
	if read:
		_check(draft.import_pack(read) and draft.current == entries and profiles.layout(7).is_empty(), "draft only")
		_check(Pack.write(target, entries, "Curve_2"), "write selected widget")
		var item := Pack.read(target, profiles.pictures)
		_check(item and draft.import_pack(item) and draft.current.Curve.visible and draft.current.Curve.metric == 3,
			"new visible curve")
		_check(draft.import_pack(item) and draft.current.has("Curve_3"), "do not overwrite an existing widget")
		draft.step(false)
		draft.step(false)
		_check(draft.current == entries, "undo single widget")
		draft.step(false)
		_check(draft.current.is_empty(), "undo layout")
		draft.step(true)
		_check(draft.commit() == OK and profiles.uses_panel(7, "", "Curve") and profiles.uses_panel(7, "", "DanMeter")
			and not profiles.uses_panel(4, "", "Curve"), "apply one key group")
	for invalid in [{"Unknown": {}}, {"Run": {"scale": "bad"}}, {"Image": {"image": "../test"}},
			{"Curve": {"script": "anything"}}, {"Run": {"center": [true,null]}}]:
		var file := FileAccess.open(target, FileAccess.WRITE)
		file.store_string(JSON.stringify({"yokko_hud": 1, "kind": "layout", "pictures": {}, "items": invalid}))
		file.close()
		_check(Pack.read(target, profiles.pictures).is_empty(), "reject invalid widget")
	print("HUD sharing: %d errors" % errors)
	quit(int(errors != 0))
