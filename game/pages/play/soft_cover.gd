extends SubViewport
## Crop and blur once on the GPU, keeping the result across idle frames.

const MAX_EDGE := 512.0
const SCALE := 0.2

func frame(art: Texture2D, extent: Vector2) -> void:
	if not art:
		$Crop.texture = null
		render_target_update_mode = UPDATE_DISABLED
		return
	var scale := minf(SCALE, MAX_EDGE / maxf(1.0, maxf(extent.x, extent.y)))
	var target := Vector2i((extent * scale).round()).maxi(2)
	if $Crop.texture == art and size == target:
		return
	$Crop.texture = art
	size = target
	render_target_update_mode = UPDATE_ONCE
