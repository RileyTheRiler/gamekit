shader_type spatial;
#include "noise.gdshaderinc"

uniform vec4 tint : source_color = vec4(0.45, 0.44, 0.43, 1.0);
uniform float wetness : hint_range(0, 1) = 0.52;
uniform float puddle_scale = 0.85;
uniform float roughness : hint_range(0, 1) = 0.76;
uniform float tiles_per_meter = 1.0;
uniform sampler2D albedo_tex : source_color, hint_default_white, repeat_enable;
uniform sampler2D normal_tex : hint_normal, repeat_enable;
uniform sampler2D orm_tex : hint_default_white, repeat_enable;
uniform bool use_albedo = false;
uniform bool use_normal = false;
uniform bool use_orm = false;

varying vec3 world_pos;

void vertex() {
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec3 n = normalize(mat3(INV_VIEW_MATRIX) * NORMAL);
	vec2 uv = world_pos.xz * tiles_per_meter;
	vec3 p = vec3(world_pos.xz * puddle_scale, 0.0);
	float basin = mix(surface_noise(p), surface_noise(p * 4.7), 0.23);
	float pool = smoothstep(0.0, 0.09, wetness * 1.09 - basin) * smoothstep(0.75, 0.98, n.y);
	float grit = surface_noise(world_pos * 35.0) - 0.5;
	vec3 base = tint.rgb;
	if (use_albedo) {
		base *= texture(albedo_tex, uv).rgb;
	}
	vec3 orm = vec3(1.0, roughness, 0.0);
	if (use_orm) {
		orm = texture(orm_tex, uv).rgb;
	}
	ALBEDO = base * (1.0 + 0.24 * grit) * mix(1.0, 0.52, pool);
	AO = orm.r;
	METALLIC = orm.b;
	ROUGHNESS = mix(clamp(orm.g + grit * 0.16, 0.04, 1.0), 0.075, pool);
	vec2 slope = vec2(grit, -grit) * 0.12;
	if (use_normal) {
		slope += texture(normal_tex, uv).rg * 2.0 - 1.0;
	}
	n.xz += slope * (1.0 - pool);
	NORMAL = normalize(mat3(VIEW_MATRIX) * n);
}
