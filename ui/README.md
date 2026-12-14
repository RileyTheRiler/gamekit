# Dialogue box

Create a dialogue row with a panel color and caption color. The center column holds any controls, including roll results or prompts. The game supplies the names, textures, choice text and callbacks. Resolve mood variants in the game before calling `speaker`.

```gdscript
const DialogueBox := preload("res://addons/gamekit/ui/dialogue_box.gd")
var dialogue := DialogueBox.new()

func _ready() -> void:
    add_child(dialogue)
    dialogue.set_anchors_and_offsets_preset(Control.PRESET_BOTTOM_WIDE)
    dialogue.speaker(dialogue.left, "Guide", portrait)
    dialogue.speaker(dialogue.right, "")
    dialogue.numbered(0, "Continue", advance)
    dialogue.focus_first()

func _unhandled_input(event: InputEvent) -> void:
    if event is InputEventKey and event.pressed and not event.echo:
        if dialogue.activate(event.physical_keycode - KEY_1):
            get_viewport().set_input_as_handled()
```

Provide a Texture2D for `portrait` and a callable for `advance`. Empty names hide a slot. `clear_actions()` immediately disconnects the previous controls from the layout before the next set is added. Render numbered buttons in order starting at index zero. Disabled buttons retain their numbers. A hidden dialogue ignores shortcuts.

Use `DialogueBox.fade_in(canvas_item)` after adding a new location to the tree. The tween is bound to that item.

Run `godot --headless --path <project> -s res://addons/gamekit/tests/dialogue_box_test.gd`, or `sh tests/run_all.sh` for every kit check.
