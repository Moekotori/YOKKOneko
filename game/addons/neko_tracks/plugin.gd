@tool
extends EditorPlugin

class Tracks extends EditorExportPlugin:
	func _get_name() -> String:
		return "NekoTracks"

	func _export_begin(_features: PackedStringArray, _debug: bool, _path: String, _flags: int) -> void:
		# Import remaps .ogg to engine streams. The external decoder needs the original bytes.
		var manifest := {}
		for file in DirAccess.get_files_at("res://assets/audio"):
			if file.get_extension().to_lower() not in ["ogg","mp3","wav","osu","qua","mc","sm","ssc","bms","bme","bml","bmson"]:
				continue
			var path := "res://assets/audio/" + file
			var data := FileAccess.get_file_as_bytes(path)
			if data.is_empty():
				push_error(TranslationServer.translate("issue.bundle.empty") % file)
				continue
			manifest[file] = FileAccess.get_sha256(path)
			add_file("res://neko_tracks/" + file + ".bin", data, false)
		add_file("res://neko_tracks/index.json", JSON.stringify(manifest).to_utf8_buffer(), false)

var _tracks: Tracks

func _enter_tree() -> void:
	_tracks = Tracks.new()
	add_export_plugin(_tracks)

func _exit_tree() -> void:
	remove_export_plugin(_tracks)
	_tracks = null
