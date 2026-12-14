extends "res://addons/gamekit/staging/set_builder.gd"
## Separate test course; no story, game-specific assets, or starter changes.
## Manual mode drives the very same fixed-step sequence as the windowed scene.
const WalkArea := preload("res://addons/gamekit/staging/walk_area.gd")
const CameraMoves := preload("res://addons/gamekit/staging/camera_moves.gd")
const KneelPose := preload("res://addons/gamekit/staging/kneel_pose.gd")
const Reach := preload("res://addons/gamekit/staging/reach.gd")
const DialogueBox := preload("res://addons/gamekit/ui/dialogue_box.gd")
const AssetCheck := preload("res://addons/gamekit/testing/asset_check.gd")

const FIXTURE := "res://addons/gamekit/tests/fixtures/figure_ok.glb"
const STEP := 1.0 / 60.0
const START := Vector3(0, 0, -3)
const GOAL := Vector3(0, 0, 3)
const BLOCK := Rect2(-0.5, -0.5, 1.0, 1.0)
const MAX_TICKS := 1500
const FACE_LIMIT := 15.0
const ARRIVAL_LIMIT := 0.075
const OFFSET := Vector3(4, 3, 5)

var manual := false
var model_path := FIXTURE
var auto_quit := false
var area := WalkArea.new()
var actor: Node3D
var anim: AnimationPlayer
var cam: Camera3D
var kneel: SkeletonModifier3D
var reach: SkeletonModifier3D
var status: Label
var skeleton: Skeleton3D
var dialogue
var failures: Array[String] = []
var trace: Array = []
var phases: Array[String] = []
var frame_ms: Array[float] = []
var max_heading_error := 0.0
var max_camera_step := 0.0
var first_bad_heading := -1
var ticks := 0
var phase_ticks := 0
var phase := "walk"
var finished := false
var restored := false
var recording := false

func _ready() -> void:
	if not manual:
		for arg in OS.get_cmdline_user_args():
			if arg.begins_with("--model="):
				model_path = arg.trim_prefix("--model=")
			elif arg == "--quit-on-finish":
				auto_quit = true
		recording = "--write-movie" in OS.get_cmdline_args()
	build_course()
	if not attach_model():
		complete()
		return
	area.plan_to(START, GOAL)
	if area.path.is_empty() or area.path[-1] != GOAL:
		fail_once("no complete planned path")
	for p in area.path:
		if not area.clear(p):
			fail_once("planned point outside permitted area: %s" % p)
	if not failures.is_empty():
		complete()
		return
	# Face the first nonzero segment before starting. Turns during travel are NOT exempt.
	for p in area.path:
		if START.distance_to(p) >= area.arrive:
			var direction := START.direction_to(p)
			actor.rotation.y = atan2(direction.x, direction.z)
			break
	anim.play("idle")
	anim.advance(0.0)
	phases.append(phase)

func build_course() -> void:
	area.limits = Rect2(-4.8, -4.8, 9.6, 9.6)
	# The visible block is smaller than the forbidden grid rectangle, leaving clearance.
	area.obstacles.append(BLOCK.grow(0.4))
	box(self, Vector3(0, -0.05, 0), Vector3(10, 0.1, 10), Color("#4a5a4f"))
	box(self, Vector3(0, 0.5, 0), Vector3(1, 1, 1), Color("#8a6a4a"))
	box(self, START - Vector3(0, 0.01, 0), Vector3(0.5, 0.02, 0.5), Color("#6b9aaf"))
	box(self, GOAL - Vector3(0, 0.01, 0), Vector3(0.5, 0.02, 0.5), Color("#dfc486"))
	var sun := DirectionalLight3D.new()
	add_child(sun)
	sun.rotation_degrees = Vector3(-50, 30, 0)
	sun.shadow_enabled = true
	light(self, Vector3(-3, 4, -3), Color.WHITE, 1.5, 15.0)
	actor = group(self, START)
	actor.set_meta("kneeling", true)
	cam = Camera3D.new()
	add_child(cam)
	cam.current = true
	CameraMoves.shot(cam, START + Vector3.UP + OFFSET, START + Vector3.UP)
	if not manual:
		var ui := CanvasLayer.new()
		add_child(ui)
		dialogue = DialogueBox.new()
		ui.add_child(dialogue)
		dialogue.set_anchors_and_offsets_preset(Control.PRESET_BOTTOM_WIDE)
		dialogue.grow_vertical = Control.GROW_DIRECTION_BEGIN
		dialogue.offset_left = 24
		dialogue.offset_right = -24
		dialogue.offset_bottom = -20
		status = Label.new()
		dialogue.actions.add_child(status)
		status.text = "Mechanics laboratory — walking course"
		dialogue.numbered(0, "Replay course", restart)
		dialogue.numbered(1, "Exit", exit_lab)

func attach_model() -> bool:
	var errors: Array = []
	var imported := AssetCheck.load_model(model_path, errors)
	if not imported is Node3D:
		if imported != null:
			imported.free()
		fail_once("cannot load rig: %s (%s)" % [model_path, errors])
		return false
	actor.add_child(imported)
	var players := imported.find_children("*", "AnimationPlayer", true, false)
	var skeletons := imported.find_children("*", "Skeleton3D", true, false)
	if players.size() != 1 or skeletons.size() != 1:
		fail_once("expected one animation player and one skeleton")
		return false
	anim = players[0] as AnimationPlayer
	var sk := skeletons[0] as Skeleton3D
	skeleton = sk
	# Alias imported loop names to the names WalkArea already expects. Local to this
	# AnimationPlayer; never change the source GLB or its cached library.
	var library := AnimationLibrary.new()
	if anim.has_animation_library(""):
		library = anim.get_animation_library("").duplicate() as AnimationLibrary
		anim.remove_animation_library("")
	anim.add_animation_library("", library)
	for required in ["idle", "walk", "sit"]:
		if anim.has_animation(required):
			continue
		var found: StringName = &""
		for clip in anim.get_animation_list():
			var short := String(clip).get_file().trim_suffix("-loop").trim_suffix("_loop")
			if short == required:
				found = clip
				break
		if found == &"":
			fail_once("missing animation: " + required)
			return false
		library.add_animation(required, anim.get_animation(found))
	anim.callback_mode_process = AnimationMixer.ANIMATION_CALLBACK_MODE_PROCESS_MANUAL
	kneel = KneelPose.new()
	kneel.active = false
	sk.add_child(kneel)
	reach = Reach.new()
	reach.active = false
	sk.add_child(reach)
	if kneel.get("chains").size() != 2 or reach.get("chain").size() != 3:
		fail_once("pose modifiers could not bind to the rig")
		return false
	return true

func fail_once(message: String) -> void:
	if not failures.has(message):
		failures.append(message)

func next_phase(value: String) -> void:
	phase = value
	phase_ticks = 0
	phases.append(value)
	if is_instance_valid(status):
		status.text = "Mechanics laboratory — " + value

func step() -> void:
	if finished:
		return
	ticks += 1
	phase_ticks += 1
	if ticks > MAX_TICKS:
		fail_once("course exceeded tick budget")
		complete()
		return
	if phase == "walk":
		var before := actor.position
		var arrived := area.move(actor, anim, STEP)
		var displacement := actor.position - before
		if not area.clear(actor.position):
			fail_once("actor left permitted area")
		if BLOCK.has_point(Vector2(actor.position.x, actor.position.z)):
			fail_once("actor centre entered visible block")
		if displacement.length_squared() > 0.00000001:
			var desired := atan2(displacement.x, displacement.z)
			var error := absf(rad_to_deg(angle_difference(actor.rotation.y, desired)))
			max_heading_error = maxf(max_heading_error, error)
			if error > FACE_LIMIT and first_bad_heading == -1:
				first_bad_heading = ticks
		if arrived:
			if actor.position.distance_to(GOAL) > ARRIVAL_LIMIT:
				fail_once("goal not reached")
			anim.play("idle", 0.2)
			next_phase("save / restore")
	elif phase == "save / restore" and phase_ticks == 30:
		restored = round_trip()
		if not restored:
			fail_once("position or facing failed disk round trip")
		anim.play("sit", 0.2)
		next_phase("sit")
	elif phase == "sit" and phase_ticks == 90:
		anim.play("idle", 0.2)
		next_phase("stand")
	elif phase == "stand" and phase_ticks == 60:
		kneel.set("weight", 1.0)
		kneel.active = true
		next_phase("kneel")
	elif phase == "kneel" and phase_ticks == 60:
		kneel.active = false
		kneel.set("weight", 0.0)
		reach.set("target", actor.to_global(Vector3(-0.35, 1.25, 0.35)))
		reach.set("weight", 1.0)
		reach.active = true
		next_phase("reach")
	elif phase == "reach" and phase_ticks == 60:
		reach.active = false
		reach.set("weight", 0.0)
		next_phase("finish")
	elif phase == "finish" and phase_ticks == 30:
		complete()
		return
	anim.advance(STEP)
	var old_cam := cam.position
	CameraMoves.follow(cam, actor.position + Vector3.UP, OFFSET, STEP)
	max_camera_step = maxf(max_camera_step, old_cam.distance_to(cam.position))
	# Compare deterministic root/camera and clip state, not rendered pixels or engine timing.
	var pose: Array = []
	for i in skeleton.get_bone_count():
		pose.append(skeleton.get_bone_pose(i))
	var clip_time := anim.current_animation_position if anim.is_playing() else 0.0
	trace.append([phase, actor.position, actor.rotation.y, cam.position, cam.rotation,
		String(anim.current_animation), snappedf(clip_time, 0.000001), pose])

func round_trip() -> bool:
	var path := "user://mechanics_lab_%s_%s.json" % [OS.get_process_id(), Time.get_ticks_usec()]
	var before := actor.position
	var yaw := actor.rotation.y
	var file := FileAccess.open(path, FileAccess.WRITE)
	if file == null:
		return false
	file.store_string(JSON.stringify({"version": 1, "position": [before.x, before.y, before.z], "yaw": yaw}, "", true, true))
	file.close()
	actor.position = START
	actor.rotation.y = yaw + 1.0
	var data = JSON.parse_string(FileAccess.get_file_as_string(path))
	var removed := DirAccess.remove_absolute(ProjectSettings.globalize_path(path))
	if not data is Dictionary or data.get("version") != 1 or removed != OK:
		return false
	var xyz = data.get("position")
	if not xyz is Array or xyz.size() != 3 or not data.has("yaw"):
		return false
	actor.position = Vector3(float(xyz[0]), float(xyz[1]), float(xyz[2]))
	actor.rotation.y = float(data.yaw)
	return actor.position.is_equal_approx(before) and is_zero_approx(angle_difference(actor.rotation.y, yaw))

func complete() -> void:
	finished = true
	if first_bad_heading >= 0:
		fail_once("facing exceeded %.1f degrees at tick %d (max %.2f)" % [FACE_LIMIT, first_bad_heading, max_heading_error])
	if not manual:
		print("LAB %s ticks=%d max_heading_deg=%.3f max_camera_step_m=%.4f restored=%s" %
			[model_path, ticks, max_heading_error, max_camera_step, restored])
		for message in failures:
			print("LAB ISSUE: " + message)
		if not recording and not frame_ms.is_empty():
			frame_ms.sort()
			var n := frame_ms.size()
			var sum := 0.0
			for value in frame_ms:
				sum += value
			print("LAB FRAME TIMING samples=%d mean_fps=%.2f p50_ms=%.3f p99_ms=%.3f max_ms=%.3f" %
				[n, 1000.0 * n / sum, frame_ms[ceili(n * 0.50) - 1], frame_ms[ceili(n * 0.99) - 1], frame_ms[-1]])
		if is_instance_valid(status):
			status.text = "Course complete — review capture" if failures.is_empty() else "Course issues: " + "; ".join(failures)
		if auto_quit:
			get_tree().quit(0 if failures.is_empty() else 1)

func _physics_process(_delta: float) -> void:
	if not manual:
		step()

func _process(delta: float) -> void:
	if not manual and not recording and not finished and delta > 0:
		frame_ms.append(delta * 1000.0)

func restart() -> void:
	get_tree().reload_current_scene()

func exit_lab() -> void:
	get_tree().quit()
