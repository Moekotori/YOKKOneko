extends RefCounted
## An empty WASAPI ID follows Windows even when the default endpoint changes.
const NAMES := ["WASAPI", "Exclusive", "ASIO"]

static func for_mode(devices: Array, mode: int, default_name: String) -> Array:
	var entries := []
	if mode != 2:
		entries.append({"id": "", "name": default_name})
	for info in devices:
		if info.mode != mode:
			continue
		if mode != 2 and info.get("is_default", false):
			entries[0].name = "%s  ·  %s" % [default_name, info.name]
		entries.append(info)
	return entries
