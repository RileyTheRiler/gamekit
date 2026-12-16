shader_type spatial;
render_mode cull_disabled;

uniform vec4 tint : source_color = vec4(0.37, 0.53, 0.23, 1.0);
uniform float base_y = 0.0;
uniform float plant_height = 1.0;
uniform vec2 wind = vec2(0.09, 0.04);
uniform float speed = 1.7;
uniform sampler2D albedo_tex : source_color, hint_default_white, repeat_enable;
uniform bool use_albedo = false;

void vertex() {
	float mask = clamp((VERTEX.y - base_y) / max(plant_height, 0.001), 0.0, 1.0);
	float phase = TIME * speed + dot(MODEL_MATRIX[3].xz, vec2(0.73, 0.41));
	float gust = sin(phase) + 0.3 * sin(phase * 2.3);
	// Convert world wind to local displacement even for rotated, scaled instances.
	vec2 offset = wind * gust * mask * mask;
	VERTEX += transpose(MODEL_NORMAL_MATRIX) * vec3(offset.x, 0.0, offset.y);
}

void fragment() {
	vec4 leaf = tint;
	if (use_albedo) {
		leaf *= texture(albedo_tex, UV);
	}
	if (leaf.a < 0.5) {
		discard;
	}
	ALBEDO = leaf.rgb;
	ROUGHNESS = 0.84;
	if (!FRONT_FACING) {
		NORMAL = -NORMAL;
	}
}
