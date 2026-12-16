extends RefCounted
## Walkable floor for one place on the XZ plane: a bounding rectangle minus blocked rectangles.
## plan_to() finds a grid path around the blocks; move() walks an actor along that path, or by
## WASD/arrow keys when no path is set, turning it to face its way and playing "walk"/"idle".
## On a sharp turn the actor turns on the spot first and only walks on once it faces within
## `turn_gate` degrees of its way, so it never walks sideways.

var limits := Rect2()
var obstacles: Array[Rect2] = []
var path: PackedVector3Array
var cell := 0.2
## Grid cells to search, in cell units. Leave empty to cover `limits` (the usual case).
var region := Rect2i()
var speed := 2.0
var arrive := 0.055
## Turning rate: the share of the remaining turn made per second (eased, frame-rate scaled).
var turn := 9.0
## Degrees between facing and the way to walk at which the actor stops to turn on the spot.
## Below half of it the actor walks at full speed; between, it slows down evenly. 0 turns this
## off (the actor never slows for a turn).
var turn_gate := 12.0


func clear(p: Vector3) -> bool:
	var flat := Vector2(p.x, p.z)
	if not limits.has_point(flat):
		return false
	for rect in obstacles:
		if rect.has_point(flat):
			return false
	return true


## True if the straight line from `a` to `b` stays on the floor and touches no block.
func clear_line(a: Vector3, b: Vector3) -> bool:
	if not clear(a) or not clear(b):
		return false
	var p := Vector2(a.x, a.z)
	var q := Vector2(b.x, b.z)
	for rect in obstacles:
		var corners := [rect.position, Vector2(rect.end.x, rect.position.y), rect.end, Vector2(rect.position.x, rect.end.y)]
		for i in 4:
			if Geometry2D.segment_intersects_segment(p, q, corners[i], corners[(i + 1) % 4]) != null:
				return false
	return true


## Plans a path from `from` to `to`. The grid is built only when asked, so blocks can change freely.
## Returns false, leaving `path` empty, when `to` is blocked or no route reaches it. Every
## segment of a planned path, from `from` to `to`, passes clear_line(), and the grid route is
## pulled straight so the path bends only where a block is in the way.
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
	# A cell is open only if its whole square is on the floor and touches no block, so moves
	# between open neighbours (diagonals only past open corners) can never cross a block.
	for x in range(grid.region.position.x, grid.region.end.x):
		for z in range(grid.region.position.y, grid.region.end.y):
			if not _open(Vector2i(x, z)):
				grid.set_point_solid(Vector2i(x, z))
	var first = _entry(grid, start, from)
	var last = _entry(grid, end, to)
	if first == null or last == null:
		return false
	var route := grid.get_point_path(first, last)
	if route.is_empty():
		return false
	var points := PackedVector3Array()
	for point in route:
		points.append(Vector3(point.x, 0, point.y))
	points.append(to)
	path = _pull(from, points)
	return true


## Drops grid points the actor can see past: from `from`, then from each kept point, keeps the
## farthest point joined to it by a clear line. Open floor gives straight lines instead of grid
## staircases, and routes bend only at real corners.
func _pull(from: Vector3, points: PackedVector3Array) -> PackedVector3Array:
	var out := PackedVector3Array()
	var at := from
	var i := 0
	while i < points.size():
		var j := points.size() - 1
		while j > i and not clear_line(at, points[j]):
			j -= 1
		out.append(points[j])
		at = points[j]
		i = j + 1
	return out


func _open(id: Vector2i) -> bool:
	var square := Rect2((Vector2(id) - Vector2(0.5, 0.5)) * cell, Vector2.ONE * cell)
	if not limits.encloses(square):
		return false
	for rect in obstacles:
		if rect.intersects(square, true):
			return false
	return true


## The open cell nearest `at`, within two cells of `near`, joined to `at` by a clear line; or null.
func _entry(grid: AStarGrid2D, near: Vector2i, at: Vector3):
	var best = null
	var best_d := INF
	for dx in range(-2, 3):
		for dz in range(-2, 3):
			var id := near + Vector2i(dx, dz)
			if not grid.region.has_point(id) or grid.is_point_solid(id):
				continue
			var p := Vector3(id.x * cell, 0, id.y * cell)
			var d := p.distance_squared_to(at)
			if d < best_d and clear_line(p, at):
				best = id
				best_d = d
	return best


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
		var heading := atan2(dir.x, dir.z)
		actor.rotation.y = lerp_angle(actor.rotation.y, heading, minf(1, delta * turn))
		var step := dir * delta * speed * _pace(absf(rad_to_deg(angle_difference(actor.rotation.y, heading))))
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
		if anim.current_animation != "walk":
			anim.play("walk", 0.2)
	elif anim.current_animation != "idle":
		anim.play("idle", 0.2)
	return false


## Share of full speed to walk at while facing `off` degrees away from the way to walk.
func _pace(off: float) -> float:
	if turn_gate <= 0.0:
		return 1.0
	return clampf((turn_gate - off) / (turn_gate * 0.5), 0.0, 1.0)
