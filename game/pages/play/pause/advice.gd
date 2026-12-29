extends VBoxContainer
## Read the same lane order as the field, including scratch and remapped keys.

const UI := preload("res://pages/song_select/palette.gd")
const Profile := preload("res://app/shortcuts.gd")

func present(snapshot: Dictionary, profile: RefCounted, message: String) -> void:
	var mask: int = snapshot.get("regrip", 0)
	var count: int = snapshot.keys
	var manual: bool = not snapshot.watch and not snapshot.get("automatic", false)
	$Regrip.visible = manual and mask != 0 and count in Profile.WIDTHS
	if $Regrip.visible:
		_show_keys(profile if profile else Profile.new(), count, mask, Profile.mania_layout(snapshot.get("format", "")))
	else:
		$Regrip.accessibility_name = ""
	if message:
		warn(message)
		return
	$Hint.modulate = UI.LIGHT
	$Hint.visible = snapshot.watch or $Regrip.visible or (manual and snapshot.get("holding", false))
	if snapshot.watch:
		$Hint.display("play.replay_hint")
	else:
		$Hint.display("play.regrip" if $Regrip.visible else "play.resume_hint")

func _show_keys(profile: RefCounted, count: int, mask: int, mania: bool) -> void:
	var names := PackedStringArray()
	var required := PackedStringArray()
	var bindings: PackedInt32Array = profile.lanes(count, mania)
	for i in count:
		names.append(str(i + 1) if OS.has_feature("mobile") else profile.lane_caption(count, i, bindings[i], mania))
		if mask & (1 << i):
			required.append(names[i])
	$Regrip.Bind(names, mask)
	$Regrip.accessibility_name = "  ".join(required)
	$Regrip.custom_minimum_size = Vector2(mini(752, count * 64), 55)

func warn(message: String) -> void:
	$Hint.display(message)
	$Hint.modulate = UI.PINK
	$Hint.show()
