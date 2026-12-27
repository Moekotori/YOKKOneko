extends RefCounted
## Derive the desktop target only from the display. Frame stalls must never
## reduce the requested rate mid-round.

static func base(hz: int) -> int:
	return hz * maxi(2, ceili(240.0 / hz))

static func target(hz: int) -> int:
	# Pick the nearest whole multiple to 480 FPS without reducing high-Hz limits.
	return maxi(base(hz), hz * roundi(480.0 / hz))
