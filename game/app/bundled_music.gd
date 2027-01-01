extends RefCounted

const INDEX := "res://neko_tracks/index.json"
const SOURCE := "res://assets/audio"

static func folder() -> String:
	if OS.has_feature("editor"):
		return ProjectSettings.globalize_path(SOURCE)
	if not FileAccess.file_exists(INDEX):
		push_error(TranslationServer.translate("issue.bundle.missing"))
		return ""
	var manifest: Variant = JSON.parse_string(FileAccess.get_file_as_string(INDEX))
	if manifest is not Dictionary or manifest.is_empty():
		push_error(TranslationServer.translate("issue.bundle.invalid"))
		return ""
	var directory := ProjectSettings.globalize_path("user://originals/" + FileAccess.get_sha256(INDEX).left(16))
	if DirAccess.make_dir_recursive_absolute(directory) != OK:
		push_error(TranslationServer.translate("issue.bundle.folder"))
		return ""
	for file: String in manifest:
		if file != file.get_file() or not file.is_valid_filename():
			push_error(TranslationServer.translate("issue.bundle.name"))
			return ""
		var dest := directory.path_join(file)
		if FileAccess.file_exists(dest) and FileAccess.get_sha256(dest) == manifest[file]:
			continue
		var blob := FileAccess.get_file_as_bytes("res://neko_tracks/" + file + ".bin")
		var temporary := dest + "." + str(OS.get_process_id()) + ".tmp"
		var output := FileAccess.open(temporary, FileAccess.WRITE)
		if not output or blob.is_empty():
			push_error(TranslationServer.translate("issue.bundle.unpack") % file)
			return ""
		output.store_buffer(blob)
		output.close()
		if FileAccess.get_sha256(temporary) != manifest[file] or DirAccess.rename_absolute(temporary, dest) != OK:
			push_error(TranslationServer.translate("issue.bundle.verify") % file)
			return ""
	return directory
