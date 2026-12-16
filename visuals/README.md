# Lighting and materials for Forward+

A generated game includes this folder at `res://addons/gamekit/visuals/`.
Add one mood per world. It owns the environment and shadow-casting key.
In a game script with a Floor mesh, use these five lines in `_ready()`.

```gdscript
var mood := preload("res://addons/gamekit/visuals/mood_presets.gd").new("golden_hour")
add_child(mood)
var library := preload("res://addons/gamekit/visuals/material_library.gd").new()
$Floor.material_override = library.material("wet_stone")
$Zone.body_entered.connect(func(_body): mood.blend_to("overcast_rain", 2.5))
```

Use an Area3D named Zone with a player-only collision mask. Other moods are
`moonlit_night` and `warm_interior`. A new blend starts at the current values.
Pass a second constructor argument such as `{"ssil": false, "ssao": false}`
to save GPU time. Shadows (`shadows`), `glow` and `fog` also default on.
Enable `volumetric_fog` separately if the frame budget allows.

Keep the library as a member to reuse materials across callbacks.
These five lines assume that library and three mesh nodes.

```gdscript
$Wall.material_override = library.material("plaster")
$Beam.material_override = library.material("wood")
var leaves := library.material("foliage").duplicate() as ShaderMaterial
leaves.set_shader_parameter("plant_height", 1.8)
$Plants.material_override = leaves
```

Plain presets are shared. Duplicate before tuning. Foliage uses local Y
from `base_y` (default 0) through `plant_height` (default 1 m) and supports
MultiMesh. Allow extra culling margin for sway. Use `wet_stone` on floors
(world XZ projection) and tune `wetness` from 0 to 1.

No assets are required. For optional CC0 Texture2D inputs, call
`library.material("stone", {"albedo": color_map, "normal": normal_map, "orm": packed_map})`.
This returns a separate material. ORM packs occlusion, roughness and metallic
in RGB. Albedo multiplies the preset tint. Foliage takes albedo with optional
cutout alpha. Foliage and `metal` use mesh UVs. Stone, plaster and wood use
world-space triplanar mapping for static architecture.
