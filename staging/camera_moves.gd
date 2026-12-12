extends RefCounted
## Camera helpers for third-person story scenes.
##   CameraMoves.shot(cam, from, at)                    cut to a fixed framing, such as a talk shot
##   CameraMoves.follow(cam, aim, offset, delta)        ease behind a walking character each frame


## Cuts the camera to `from`, looking at `at`.
static func shot(cam: Camera3D, from: Vector3, at: Vector3) -> void:
	cam.position = from
	cam.look_at(at)


## Eases the camera toward aim + offset and turns it toward aim. `rate` is how fast it catches up
## (per second); `reach` is how far ahead its current look point sits while it turns.
static func follow(cam: Camera3D, aim: Vector3, offset: Vector3, delta: float, rate := 1.9, reach := 8.9) -> void:
	var weight := minf(1, delta * rate)
	cam.position = cam.position.lerp(aim + offset, weight)
	cam.look_at((-cam.global_basis.z * reach + cam.position).lerp(aim, weight))
