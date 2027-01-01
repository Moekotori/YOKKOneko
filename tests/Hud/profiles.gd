extends SceneTree
## Use a fresh temporary APPDATA with NEKO_ISOLATED_LIBRARY pointing to it.
const Profiles := preload("res://app/hud_profiles.gd")
const Draft := preload("res://pages/play/hud/draft.gd")
const A := "8bd9ad64-f771-49c4-a774-d609c2f3d8e1"
const B := "726e3afe-5704-456e-acd5-14dff379785b"
var errors := 0

func _check(ok: bool, message: String) -> void:
	if not ok:
		errors += 1
		push_error(message)

func _initialize() -> void:
	var folder := OS.get_environment("NEKO_ISOLATED_LIBRARY").replace("\\", "/").simplify_path()
	if folder.is_empty() or not ProjectSettings.globalize_path("user://").simplify_path().begins_with(folder + "/") \
			or FileAccess.file_exists(Profiles.FILE):
		printerr("Use a new isolated profile")
		quit(1)
		return
	var legacy := ConfigFile.new()
	legacy.set_value("4", "Score", {"visible": false})
	legacy.set_value("7", "PlayArea", {"scale": 75, "width": 90})
	legacy.set_value("0", "HitError", {"show_ms": true})
	legacy.set_value("skin/unknown/4", "Track", {"visible": true})
	_check(legacy.save(Profiles.FILE) == OK, "seed previous format")
	var store := Profiles.new(true)
	var original := store.layout(4)
	_check(original == {"Score": {"visible": false}} and store.layout(4, A) == original
		and store.layout(7, A).PlayArea.scale == 75 and store.layout(16, B).HitError.show_ms, "inherit numeric sections")
	var draft := Draft.new(store, 4, {})
	draft.select_skin(A)
	draft.replace(-1)
	draft.select_skin(B)
	draft.begin()
	draft.change("scale", 84)
	draft.finish()
	draft.mode = 7
	draft.copy_from(B, 4)
	draft.select_skin("")
	draft.replace(-1)
	_check(draft.commit() == OK, "commit multiple skins and groups")
	store = Profiles.new(true)
	_check(store.layout(4, A).is_empty() and store.layout(4) == original and store.layout(4, B).PlayArea.scale == 84,
		"explicit reset stays empty without affecting siblings or the old default")
	_check(store.layout(7, B).PlayArea.scale == 84 and store.layout(7, A).PlayArea.scale == 75
		and store.layout(7).is_empty(), "built-in layout is independent too")
	var copy := store.layout(4, B)
	copy.PlayArea.scale = 117
	_check(store.layout(4, B).PlayArea.scale == 84, "layout read is isolated")
	var options := {}
	options.PlayArea = {"width": 110}
	options.HitError = {"show_ms": true}
	_check(store.save({0: options}, A) == OK and Profiles.new(true).layout(16, A) == options,
		"dot-assigned playfield and timing preferences survive reload")
	var reset := Draft.new(store, 4, {})
	reset.select_skin(B)
	reset.restore_all()
	_check(reset.current.is_empty() and reset.source_layout(A, 7).is_empty() and reset.source_layout("", 0).is_empty(),
		"reset all includes unvisited profiles")
	reset.step(false)
	_check(reset.current.PlayArea.scale == 84 and reset.source_layout(A, 7).PlayArea.scale == 75, "one undo for global reset")
	reset.step(true)
	_check(reset.clearing and reset.current.is_empty() and Profiles.new(true).layout(4, B).PlayArea.scale == 84,
		"discarding reset leaves disk intact")
	# Make the staging path unwritable and verify failed Apply does not change the live profiles.
	var staging := Profiles.FILE + ".tmp"
	_check(DirAccess.make_dir_absolute(staging) == OK, "block temporary file")
	_check(reset.commit() != OK and store.modified() and Profiles.new(true).layout(4, B).PlayArea.scale == 84,
		"write failure preserves the previous profiles")
	_check(DirAccess.remove_absolute(staging) == OK, "remove empty blocker")
	_check(reset.commit() == OK and not Profiles.new(true).modified(), "retry clears all old and new profiles")
	print("HUD profiles: %d errors" % errors)
	quit(int(errors != 0))
