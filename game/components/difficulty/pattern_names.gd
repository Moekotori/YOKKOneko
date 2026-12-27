extends RefCounted
## The library and filter syntax use stable names. Only presentation uses these keys.
const KEYS := {
	"Stream": "patterns.stream", "Jumpstream": "patterns.jumpstream",
	"Handstream": "patterns.handstream", "Chordstream": "patterns.chordstream",
	"Bracketing": "patterns.bracketing", "Stamina": "patterns.stamina",
	"Jack": "patterns.jack", "JackSpeed": "patterns.jackspeed",
	"Chordjack": "patterns.chordjack", "Technical": "patterns.technical", "LN": "patterns.ln",
}

static func key(skill: String) -> StringName:
	return StringName(KEYS.get(skill, skill))

static func axes(keys: int) -> Array[String]:
	return ["Stream", "Chordstream" if keys == 7 else "Jumpstream", "Bracketing" if keys == 7 else "Handstream",
		"Stamina", "JackSpeed", "Chordjack", "Technical"]
