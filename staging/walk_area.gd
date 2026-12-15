extends RefCounted
## Walkable floor for one place on the XZ plane: a bounding rectangle minus blocked rectangles.
## plan_to() finds a grid path around the blocks; move() walks an actor along that path, or by
## WASD/arrow keys when no path is set, turning it to face its way and playing "walk"/"idle".

var limits := Rect2()
var obstacles: Array[Rect2] = []
var path: PackedVector3Array
var cell := 0.2
## Grid cells to search, in cell units. Leave empty to cover `limits` (the usual case).
var region := Rect2i()
var speed := 2.0
var arrive := 0.055


func clear(p: Vector3) -> bool:
	var flat := Vector2(p.x, p.z)
	if not limits.has_point(flat):
		return false
	for rect in obstacles:
		if rect.has_point(flat):
			return false
	return true


## Plans a path from `from` to `to`. The grid is built only when asked, so blocks can change freely.
## Returns false, leaving `path` empty, when `to` is blocked or no route reaches it.
func plan_to(from: Vector3, to: Vector3) -> bool:
	path.clear()
	if not clear(to):
		return false
	var grid := AStarGrid2D.new()
	grid.region = region if region.has_area() else Rect2i(Vector2i((limits.position / cell).floor()) - Vector2i.ONE, Vector2i((limits.size / cell).ceil()) + Vector2i(3, 3))
	grid.cell_size = Vector2.ONE * cell
	grid.diagonal_mode = AStarGrid2D.DIAGONAL_MODE_ONLY_IF_NO_OBSTACLES
	grid.update()
	var start := Vector2i((Vector2(from.x, from.z) / cell).round())
	var end := Vector2i((Vector2(to.x, to.z) / cell).round())
	if not grid.region.has_point(start) or not grid.region.has_point(end):
		push_error("walk_area: %s or %s is outside the walk grid %s" % [from, to, grid.region])
		return false
	for x in range(grid.region.position.x, grid.region.end.x):
		for z in range(grid.region.position.y, grid.region.end.y):
			var id := Vector2i(x, z)
			if id != start and id != end and not clear(Vector3(x * cell, 0, z * cell)):
				grid.set_point_solid(id)
	var route := grid.get_point_path(start, end)
	if route.is_empty():
		return false
	# The start and end cells stay open so a nearby actor or goal can use them, but their centres
	# may sit inside a block: skip the start centre and finish exactly on `to` instead.
	for i in range(route.size() - 1):
		var p := Vector3(route[i].x, 0, route[i].y)
		if i > 0 or clear(p):
			path.append(p)
	path.append(to)
	return true


## Moves the actor one frame. Returns true on the frame it reaches the end of a planned path.
func move(actor: Node3D, anim: AnimationPlayer, delta: float) -> bool:
	var dir := Vector3.ZERO
	if not path.is_empty():
		while not path.is_empty() and actor.position.distance_to(path[0]) < arrive:
			path.remove_at(0)
		if path.is_empty():
			return true
		dir = actor.position.direction_to(path[0])
	else:
		for pair in [[KEY_W, KEY_UP, Vector3.FORWARD], [KEY_S, KEY_DOWN, Vector3.BACK], [KEY_A, KEY_LEFT, Vector3.LEFT], [KEY_D, KEY_RIGHT, Vector3.RIGHT]]:
			if Input.is_physical_key_pressed(pair[0]) or Input.is_physical_key_pressed(pair[1]):
				dir += pair[2]
		dir = dir.normalized()
	if dir.length_squared() > 0.01:
		var step := dir * delta * speed
		if not path.is_empty():
			# A block may have moved onto the route since it was planned: stop rather than walk through.
			if not clear(actor.position + step):
				path.clear()
				if anim.current_animation != "idle":
					anim.play("idle", 0.2)
				return false
			actor.position += step
		elif clear(actor.position + step):
			actor.position += step
		elif clear(actor.position + Vector3(step.x, 0, 0)):
			actor.position.x += step.x
		elif clear(actor.position + Vector3(0, 0, step.z)):
			actor.position.z += step.z
		actor.rotation.y = lerp_angle(actor.rotation.y, atan2(dir.x, dir.z), minf(1, delta * 9))
		if anim.current_animation != "walk":
			anim.play("walk", 0.2)
	elif anim.current_animation != "idle":
		anim.play("idle", 0.2)
	return false
