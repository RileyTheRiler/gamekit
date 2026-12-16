extends SceneTree
## Checks walk_area paths on a floor like the starter's, including its far side, and that no
## planned route or planned walk enters a block (unreachable goals give no path at all).
## Also walks sharp corners at a fixed 60 Hz tick: every tick that moves the actor must move it
## within 15 degrees of its facing, and two runs of the same walk must match exactly.
## Run: godot --headless --path <project> -s res://addons/gamekit/tests/walk_area_test.gd

const WalkArea := preload("res://addons/gamekit/staging/walk_area.gd")


func _init() -> void:
	var fails := []
	var a := WalkArea.new()
	a.limits = Rect2(-4.8, -4.8, 9.6, 9.6)
	a.obstacles.append(Rect2(1.0, -1.5, 1.0, 1.0))
	for goal in [Vector3(4, 0, -1), Vector3(-4.5, 0, -4.5), Vector3(4.5, 0, 4.5), Vector3(1.5, 0, -3)]:
		a.plan_to(Vector3(1.5, 0, 1), goal)
		if a.path.is_empty() or a.path[a.path.size() - 1] != goal:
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
	_check_turns(fails)
	_check_open_diagonal(fails)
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


## Walks 45, 90 and 180 degree corners and a planned route round a block, tick by tick.
func _check_turns(fails: Array) -> void:
	var anim := _anim()
	root.add_child(anim)
	var block := Rect2(-0.5, -0.5, 1.0, 1.0)
	for case in [
			["45 degree corner", [], PackedVector3Array([Vector3(0, 0, 1), Vector3(1, 0, 2)])],
			["90 degree corner", [], PackedVector3Array([Vector3(0, 0, 1), Vector3(1, 0, 1)])],
			["zigzag", [], PackedVector3Array([Vector3(0, 0, 0.6), Vector3(0.6, 0, 0.6), Vector3(0.6, 0, 1.2), Vector3(0, 0, 1.8)])],
			["about turn", [], PackedVector3Array([Vector3(0, 0, 1), Vector3(0, 0, -1)])],
			["route round a block", [block.grow(0.4)], PackedVector3Array()]]:
		var start := Vector3(0, 0, -3) if case[2].is_empty() else Vector3.ZERO
		var runs := []
		for run in 2:
			var w := WalkArea.new()
			w.limits = Rect2(-4.8, -4.8, 9.6, 9.6)
			w.obstacles.assign(case[1])
			if case[2].is_empty():
				if not w.plan_to(start, Vector3(0, 0, 3)):
					fails.append("%s: no route" % case[0])
					break
			else:
				w.path = case[2].duplicate()
			var goal: Vector3 = w.path[w.path.size() - 1]
			var actor := Node3D.new()
			actor.position = start
			var to := start.direction_to(w.path[0])
			actor.rotation.y = atan2(to.x, to.z)
			var trace := []
			var worst := 0.0
			var arrived := false
			for tick in 1200:
				var before := actor.position
				arrived = w.move(actor, anim, 1.0 / 60)
				var moved := actor.position - before
				if not w.clear(actor.position) or block.has_point(Vector2(actor.position.x, actor.position.z)) and not case[1].is_empty():
					fails.append("%s: walked into a block at tick %d, %s" % [case[0], tick, actor.position])
					break
				if moved.length_squared() > 0.00000001:
					var off := absf(rad_to_deg(angle_difference(actor.rotation.y, atan2(moved.x, moved.z))))
					worst = maxf(worst, off)
					if off > 15.0:
						fails.append("%s: tick %d moved %.2f degrees off its facing" % [case[0], tick, off])
						break
				trace.append([actor.position, actor.rotation.y])
				if arrived:
					break
			if not arrived or actor.position.distance_to(goal) > w.arrive:
				fails.append("%s: never arrived, ended at %s" % [case[0], actor.position])
			runs.append(trace)
			actor.free()
			if run == 0:
				print("walk_area %s: %d ticks, max heading error %.2f degrees" % [case[0], trace.size(), worst])
		if runs.size() == 2 and runs[0] != runs[1]:
			fails.append("%s: two runs of the same walk differ" % case[0])
	anim.free()


## A long diagonal across open floor: the grid's staircase is pulled into one straight line,
## so the walk never stops to turn and takes about distance / speed.
func _check_open_diagonal(fails: Array) -> void:
	var w := WalkArea.new()
	w.limits = Rect2(-3.4, -0.3, 5.45, 5.3)
	var from := Vector3(-0.4, 0, 4.35)
	var goal := Vector3(-1.8, 0, 0.45)
	if not w.plan_to(from, goal):
		fails.append("open diagonal: no path")
		return
	var points := w.path.size()
	var at := from
	var last := Vector3.ZERO
	for p in w.path:
		var leg := at.direction_to(p)
		if last != Vector3.ZERO and rad_to_deg(last.angle_to(leg)) > w.turn_gate:
			fails.append("open diagonal: path kinks at %s: %s" % [at, w.path])
			break
		last = leg
		at = p
	var anim := _anim()
	root.add_child(anim)
	var actor := Node3D.new()
	actor.position = from
	var to := from.direction_to(w.path[0])
	actor.rotation.y = atan2(to.x, to.z)
	var ticks := 0
	var worst := 0.0
	var arrived := false
	while ticks < 600 and not arrived:
		ticks += 1
		var before := actor.position
		arrived = w.move(actor, anim, 1.0 / 60)
		var moved := actor.position - before
		if moved.length_squared() > 0.00000001:
			worst = maxf(worst, absf(rad_to_deg(angle_difference(actor.rotation.y, atan2(moved.x, moved.z)))))
	print("walk_area open diagonal: %d points, %d ticks, max heading error %.2f degrees" % [points, ticks, worst])
	if not arrived or ticks / 60.0 > 2.6:
		fails.append("open diagonal: %.2f m took %.2f s (arrived %s), want under 2.6 s" % [from.distance_to(goal), ticks / 60.0, arrived])
	if worst > 15.0:
		fails.append("open diagonal: moved %.2f degrees off its facing" % worst)
	actor.free()
	anim.free()


func _anim() -> AnimationPlayer:
	var lib := AnimationLibrary.new()
	lib.add_animation("walk", Animation.new())
	lib.add_animation("idle", Animation.new())
	var anim := AnimationPlayer.new()
	anim.add_animation_library("", lib)
	return anim
