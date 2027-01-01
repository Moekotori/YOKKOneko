extends SceneTree
## Inspect the packed scenes after instancing under their actual parents.
func _initialize() -> void:
	_check.call_deferred()

func _check() -> void:
	var args := OS.get_cmdline_user_args()
	if args.size() != 1 or not ProjectSettings.load_resource_pack(args[0]):
		printerr("Expected the absolute path to the exported Windows PCK")
		quit(1)
		return
	root.size = Vector2i(2560, 1440)
	var app := load("res://app/windows.tscn").instantiate() as Node
	root.add_child(app)
	await process_frame
	var failed := false
	for path in ["Settings", "Play/Field", "Play/PauseMenu", "Play/Overlay"]:
		var control := app.get_node_or_null(path) as Control
		if not control or not control.get_global_rect().is_equal_approx(root.get_visible_rect()):
			printerr("Exported control does not fill the viewport: ", path)
			failed = true
	var bars := app.get_node("Play/Select/Surface/Bars") as Control
	var footer := bars.get_node("Footer") as Control
	if bars.size.x <= 0 or not is_equal_approx(footer.size.x, bars.size.x) \
			or footer.anchor_top != 1 or footer.anchor_bottom != 1:
		printerr("Exported song footer lost its bottom anchors")
		failed = true
	app.queue_free()
	await process_frame
	if not failed:
		print("Packed layout OK")
	quit(int(failed))
