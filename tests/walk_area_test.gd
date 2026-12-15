extends SceneTree
## Checks walk_area paths on a floor like the starter's, including its far side, and that no
## planned route or planned walk enters a block (unreachable goals give no path at all).
## Run: godot --headless --path <project> -s res://addons/gamekit/tests/walk_area_test.gd

const WalkArea := preload("res://addons/gamekit/staging/walk_area.gd")


func _init() -> void:
	var fails := []
	var a := WalkArea.new()
	a.limits = Rect2(-4.8, -4.8, 9.6, 9.6)
	a.obstacles.append(Rect2(1.0, -1.5, 1.0, 1.0))
	for goal in [Vector3(4, 0, -1), Vector3(-4.5, 0, -4.5), Vector3(4.5, 0, 4.5), Vector3(1.5, 0, -3)]:
		a.plan_to(Vector3(1.5, 0, 1), goal)
		if a.path.size() < 3 or a.path[a.path.size() - 1] != goal:
			fails.append("no path to %s: %s" % [goal, a.path])
		var crossing = _crossing(a, Vector3(1.5, 0, 1))
		if crossing != null:
			fails.append("path to %s crosses a block at %s" % [goal, crossing])
	# A clear goal right on a block's edge: the route ends on the goal, not on the blocked cell centre.
	var edge := Vector3(0.95, 0, -1)
	if not a.plan_to(Vector3(-2, 0, -1), edge) or a.path[a.path.size() - 1] != edge:
		fails.append("no path to the block's edge at %s: %s" % [edge, a.path])
	var crossing = _crossing(a, Vector3(-2, 0, -1))
	if crossing != null:
		fails.append("path to the block's edge crosses the block at %s: %s" % [crossing, a.path])
	# A goal inside a block, and a clear goal walled in on every side, give no path at all.
	if a.plan_to(Vector3(1.5, 0, 1), Vector3(1.5, 0, -1)) or not a.path.is_empty():
		fails.append("goal inside a block still gave a path: %s" % a.path)
	var pocket := WalkArea.new()
	pocket.limits = a.limits
	pocket.obstacles.append_array([Rect2(2, 2, 2, 0.4), Rect2(2, 3.6, 2, 0.4), Rect2(2, 2, 0.4, 2), Rect2(3.6, 2, 0.4, 2)])
	if pocket.plan_to(Vector3(-3, 0, -3), Vector3(3, 0, 3)) or not pocket.path.is_empty():
		fails.append("walled-in goal still gave a path: %s" % pocket.path)
	# A block dropped onto a planned route: move() stops at the block instead of walking through it.
	var hall := WalkArea.new()
	hall.limits = a.limits
	hall.plan_to(Vector3(-3, 0, 0), Vector3(3, 0, 0))
	hall.obstacles.append(Rect2(-0.5, -4.8, 1, 9.6))
	var actor := Node3D.new()
	actor.position = Vector3(-3, 0, 0)
	var anim := _anim()
	root.add_child(anim)
	for frame in 600:
		if hall.move(actor, anim, 1.0 / 60) or hall.path.is_empty():
			break
		if not hall.clear(actor.position):
			fails.append("planned walk entered a block at %s" % actor.position)
			break
	if actor.position.x > -0.5:
		fails.append("planned walk passed through a block, ended at %s" % actor.position)
	if actor.position.x <= -1.0:
		fails.append("planned walk never reached the dropped block, ended at %s" % actor.position)
	if anim.current_animation != "idle":
		fails.append("walk stopped at a block but plays '%s', not idle" % anim.current_animation)
	# Start and end cells near a block: the first and last legs must not cut through it either.
	for case in [
			["off-grid corner", Rect2(0.92, -1.5, 1.0, 1.0), Vector3(1.2, 0, -1.6), Vector3(0.91, 0, -1.45)],
			["thin wall", Rect2(0.95, -4.8, 0.1, 9.6), Vector3(2.0, 0, 0), Vector3(0.94, 0, 0)]]:
		var c := WalkArea.new()
		c.limits = a.limits
		c.obstacles.append(case[1])
		var ok: bool = c.plan_to(case[2], case[3])
		var cut = _crossing(c, case[2])
		if cut != null:
			fails.append("%s: path crosses the block at %s: %s" % [case[0], cut, c.path])
		if ok != not c.path.is_empty():
			fails.append("%s: plan_to returned %s with path %s" % [case[0], ok, c.path])
		if case[0] == "off-grid corner" and (not ok or c.path[c.path.size() - 1] != case[3]):
			fails.append("%s: reachable goal gave no path: %s" % [case[0], c.path])
	actor.free()
	anim.free()
	# A game may still set its own grid; a goal outside it gives no path instead of a straight line.
	a.region = Rect2i(-5, -5, 10, 10)
	a.plan_to(Vector3.ZERO, Vector3(4, 0, 4))
	if not a.path.is_empty():
		fails.append("goal outside a set region still gave a path: %s" % a.path)
	print("PASS walk_area" if fails.is_empty() else "FAIL walk_area\n" + "\n".join(PackedStringArray(fails)))
	quit(0 if fails.is_empty() else 1)


## First point on the straight segments from `from` through `a.path` that is not clear, or null.
func _crossing(a, from: Vector3):
	var at := from
	for p in a.path:
		var steps := ceili(at.distance_to(p) / (a.cell / 8)) + 1
		for i in steps + 1:
			var q: Vector3 = at.lerp(p, float(i) / steps)
			if not a.clear(q):
				return q
		at = p
	return null


func _anim() -> AnimationPlayer:
	var lib := AnimationLibrary.new()
	lib.add_animation("walk", Animation.new())
	lib.add_animation("idle", Animation.new())
	var anim := AnimationPlayer.new()
	anim.add_animation_library("", lib)
	return anim
