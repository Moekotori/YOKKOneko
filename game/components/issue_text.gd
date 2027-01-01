extends RefCounted
## Resolves the locale-neutral messages sent by Core.Issue. Only named fields
## contain nested reasons. Filenames, parser fields and device codes are data.

const FALLBACK := &"issue.system.fallback"
const REASON_FIELDS := {
	"issue.file": [1],
	"issue.sim.difficulty": [1],
	"issue.join": [0, 1],
	"issue.audio.operation": [0, 1],
	"issue.audio.open": [0, 1],
	"issue.audio.output": [0],
	"issue.audio.asio_list": [0],
	"issue.audio.wasapi_list": [0],
}
var _reason: String

func _init(reason: String) -> void:
	_reason = reason

func text() -> String:
	return render(_reason)

static func dynamic(message: String) -> bool:
	return message.begins_with("issue.") or message.begins_with('["issue.') or \
		message.begins_with('["library.') or message.begins_with('["audio.')

static func render(reason: String, depth := 0) -> String:
	if reason.is_empty():
		return ""
	if depth > 8:
		return TranslationServer.translate(FALLBACK)
	if not reason.begins_with('["'):
		var translated := String(TranslationServer.translate(reason))
		if translated == reason or translated.contains("%s"):
			return TranslationServer.translate(FALLBACK)
		return translated
	var packet := JSON.new()
	if packet.parse(reason) != OK or not packet.data is Array:
		return TranslationServer.translate(FALLBACK)
	var fields: Array = packet.data
	if fields.size() < 2 or fields.size() > 5 or not fields.all(func(v: Variant) -> bool: return v is String):
		return TranslationServer.translate(FALLBACK)
	var key: String = fields.pop_front()
	var template := String(TranslationServer.translate(key))
	if template == key:
		return TranslationServer.translate(FALLBACK)
	match key:
		"library.full":
			return template.format(fields) if fields.size() == 1 else TranslationServer.translate(FALLBACK)
		"library.dropped", "audio.stopped":
			return template.format(fields) if fields.size() == 2 else TranslationServer.translate(FALLBACK)
		"audio.exclusive_failed":
			if fields.size() != 1:
				return TranslationServer.translate(FALLBACK)
			return template.format([render(fields[0], depth + 1)])
	if not key.begins_with("issue.") or template.count("%s") != fields.size():
		return TranslationServer.translate(FALLBACK)
	for index: int in REASON_FIELDS.get(key, []):
		# Newer audio libraries can return numeric codes unknown to this build.
		if key.begins_with("issue.audio.") and (fields[index] == "ASIO" or fields[index].is_valid_int()):
			continue
		fields[index] = render(fields[index], depth + 1)
	return template % fields

static func lines(reasons: PackedStringArray, separator := "\n") -> String:
	var messages := PackedStringArray()
	for reason in reasons:
		messages.append(render(reason))
	return separator.join(messages)
