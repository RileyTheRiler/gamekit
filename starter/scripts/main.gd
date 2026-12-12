extends "res://addons/gamekit/staging/set_builder.gd"
## Starter scene: a lit floor with two blocks, a walking stand-in, and the story box.
## Walk with WASD or arrows. Click the floor to walk there. Number keys pick story choices.
## Replace the capsule with a rigged .glb (it needs "walk" and "idle" clips) and the story file with your own.

const WalkArea := preload("res://addons/gamekit/staging/walk_area.gd")
const Runner := preload("res://addons/gamekit/story/story_runner.gd")

var area := WalkArea.new()
var story := Runner.new()
var hero: Node3D
var anim: AnimationPlayer
var cam: Camera3D
var text: Label
var choices: Array = []


func _ready() -> void:
	var sun := DirectionalLight3D.new()
	add_child(sun)
	sun.rotation_degrees = Vector3(-50, 30, 0)
	box(self, Vector3(0, -0.05, 0), Vector3(10, 0.1, 10), Color("#4a5a4f"))
	box(self, Vector3(1.5, 0.5, -1), Vector3(1, 1, 1), Color("#8a6a4a"))
	box(self, Vector3(-2, 0.5, 1.5), Vector3(1.4, 1, 0.8), Color("#8a6a4a"))
	area.limits = Rect2(-4.8, -4.8, 9.6, 9.6)
	area.obstacles.append(Rect2(1.0, -1.5, 1.0, 1.0))
	area.obstacles.append(Rect2(-2.7, 1.1, 1.4, 0.8))
	hero = group(self, Vector3(0, 0, 2))
	post(hero, Vector3(0, 0.85, 0), 0.3, 1.7, Color("#c9a26b"))
	anim = AnimationPlayer.new()
	hero.add_child(anim)
	var clips := AnimationLibrary.new()
	clips.add_animation("walk", Animation.new())
	clips.add_animation("idle", Animation.new())
	anim.add_animation_library("", clips)
	cam = Camera3D.new()
	add_child(cam)
	cam.position = Vector3(0, 7, 8)
	cam.look_at(Vector3.ZERO)
	var ui := CanvasLayer.new()
	add_child(ui)
	text = Label.new()
	text.position = Vector2(24, 24)
	text.autowrap_mode = TextServer.AUTOWRAP_WORD
	text.size = Vector2(700, 300)
	ui.add_child(text)
	story.state_inputs = PackedStringArray(["hour", "mood", "items", "shown"])
	story.load_story("res://data/story.json")
	story.st = {"hour": 6, "mood": "calm", "items": ["map", "key"], "shown": [], "flags": {}, "transcript": []}
	show_node("door")


func show_node(id: String) -> void:
	var n: Dictionary = story.nodes[id]
	var lines: Array = story.paras(n.get("text"))
	choices = story.build_choices(n) if n.has("choices") else []
	for i in choices.size():
		lines.append("%d. %s" % [i + 1, choices[i].t])
	text.text = "\n".join(PackedStringArray(lines))


func _unhandled_input(event: InputEvent) -> void:
	if event is InputEventKey and event.pressed and event.keycode >= KEY_1 and event.keycode <= KEY_9:
		var i: int = event.keycode - KEY_1
		if i < choices.size():
			var c: Dictionary = choices[i]
			story.run_fx(c.item.get("fx"), c.it)
			show_node(story.value(c.item.next, c.it))
	elif event is InputEventMouseButton and event.pressed and event.button_index == MOUSE_BUTTON_LEFT:
		var from := cam.project_ray_origin(event.position)
		var dir := cam.project_ray_normal(event.position)
		if dir.y < -0.01:
			var hit := from + dir * (-from.y / dir.y)
			if area.clear(hit):
				area.plan_to(hero.position, hit)


func _physics_process(delta: float) -> void:
	area.move(hero, anim, delta)
