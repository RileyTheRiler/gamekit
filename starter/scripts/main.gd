extends "res://addons/gamekit/staging/set_builder.gd"
## Starter scene: a lit floor with two blocks, a walking stand-in, and the story box.
## Walk with WASD or arrows. Click the floor to walk there. Number keys pick story choices.
## Replace the capsule with a rigged .glb (it needs "walk" and "idle" clips) and the story file with your own.

const WalkArea := preload("res://addons/gamekit/staging/walk_area.gd")
const Runner := preload("res://addons/gamekit/story/story_runner.gd")
const MoodPresets := preload("res://addons/gamekit/visuals/mood_presets.gd")
const MaterialLibrary := preload("res://addons/gamekit/visuals/material_library.gd")

var area := WalkArea.new()
var story := Runner.new()
var mood: WorldEnvironment
var materials := MaterialLibrary.new()
var hero: Node3D
var anim: AnimationPlayer
var cam: Camera3D
const DialogueBox := preload("res://addons/gamekit/ui/dialogue_box.gd")
var dialogue := DialogueBox.new()
var text: Label


func _ready() -> void:
	mood = MoodPresets.new("golden_hour")
	add_child(mood)
	box(self, Vector3(0, -0.05, 0), Vector3(10, 0.1, 10), Color("#4a5a4f")).material_override = materials.material("wet_stone")
	box(self, Vector3(1.5, 0.5, -1), Vector3(1, 1, 1), Color("#8a6a4a")).material_override = materials.material("stone")
	box(self, Vector3(-2, 0.5, 1.5), Vector3(1.4, 1, 0.8), Color("#8a6a4a")).material_override = materials.material("wood")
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
	ui.add_child(dialogue)
	dialogue.set_anchors_and_offsets_preset(Control.PRESET_BOTTOM_WIDE)
	dialogue.grow_vertical = Control.GROW_DIRECTION_BEGIN
	dialogue.offset_left = 24
	dialogue.offset_right = -24
	dialogue.offset_bottom = -20
	DialogueBox.fade_in(dialogue, 0.3)
	story.state_inputs = PackedStringArray(["hour", "mood", "items", "shown"])
	story.load_story("res://data/story.json")
	story.st = {"hour": 6, "mood": "calm", "items": ["map", "key"], "shown": [], "flags": {}, "transcript": []}
	show_view(story.enter("door"))


## Shows a view from story.enter or story.choose: its text, then numbered choices (none at an ending).
func show_view(v: Dictionary) -> void:
	dialogue.clear_actions()
	text = Label.new()
	text.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	text.text = "\n".join(PackedStringArray(v.get("paras", [])))
	dialogue.actions.add_child(text)
	for i in v.get("choices", []).size():
		dialogue.numbered(i, v.choices[i].t, choose.bind(i))


func choose(index: int) -> void:
	show_view(story.choose(story.st, index))


func _unhandled_input(event: InputEvent) -> void:
	if event is InputEventKey and event.pressed and not event.echo:
		if event.keycode >= KEY_1 and event.keycode <= KEY_9 and dialogue.activate(event.keycode - KEY_1):
			get_viewport().set_input_as_handled()
	elif event is InputEventMouseButton and event.pressed and event.button_index == MOUSE_BUTTON_LEFT:
		var from := cam.project_ray_origin(event.position)
		var dir := cam.project_ray_normal(event.position)
		if dir.y < -0.01:
			var hit := from + dir * (-from.y / dir.y)
			if area.clear(hit):
				area.plan_to(hero.position, hit)


func _physics_process(delta: float) -> void:
	area.move(hero, anim, delta)
