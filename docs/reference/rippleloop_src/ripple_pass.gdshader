shader_type canvas_item;

// Ripple pre-pass: computes ring distortion and brightness once per frame for the
// entire screen, so all 8 water-band shaders can sample the result instead of each
// running the full impact-point loop. Rendered into a 640x360 SubViewport.
//
// UV here IS screen UV (full-screen ColorRect inside the SubViewport), so
// sprite_uv_offset_y is not needed. The distortion math is identical to
// water_shader.gdshader -- diff = snapped_UV - impact_uv gives the same
// screen-UV delta in both shaders.
//
// Encoding (RGBA8):
//   R = distort_offset.x / (2 * DISTORT_ENCODE_MAX) + 0.5
//   G = distort_offset.y / (2 * DISTORT_ENCODE_MAX) + 0.5
//   B = ring_mask clamped to [0, 1]
//   A = 1.0 (unused)
//
// DISTORT_ENCODE_MAX = 0.15 covers worst realistic case (~4 rings fully overlapping).
// Precision at RGBA8: 0.3 / 255 ≈ 0.0012 UV = 0.75 px -- imperceptible.

uniform int current_nb_impact_points = 0;
uniform vec4[30] impact_points; // vec4(screen_uv_x, screen_uv_y, impact_time, force)
uniform float time = 0.0;

// Ring constants -- must stay in sync with water_shader.gdshader.
const float ring_speed = 0.05;
const float ring_width = 0.003;
const float ring_hold_time = 1.0;
const float ring_fade_duration = 0.8;
const float ring_brightness = 1.0;
const int   nb_rings = 1;
const float ring_interval = 0.5;
const float ring_distort_strength = 0.03;
const float ring_distort_freq = 200.0;
const float ring_distort_tightness = 2000.0;
// Interior wake: oscillations behind the ring that decay gradually (simulates water settling).
// Uses exp(-x * decay) -- linear exponent gives a longer tail than the Gaussian used at the edge.
const float ring_interior_freq = 80.0;    // oscillation frequency inside the ring
const float ring_interior_decay = 30.0;   // decay rate inward (lower = extends further)
const float ring_interior_strength = 0.6; // amplitude relative to ring_distort_strength
const float ring_aspect_ratio = 1.8;
const float perspective_depth_range = 0.8;

const float DISTORT_ENCODE_MAX = 0.15;

void fragment() {
	const vec2 GAME_RES = vec2(640.0, 360.0);
	vec2 snapped_UV = (floor(UV * GAME_RES) + 0.5) / GAME_RES;
	// UV is screen UV for a full-screen ColorRect -- no sprite_uv_offset_y needed.
	float screen_y_frag = snapped_UV.y;

	vec2 distort_offset = vec2(0.0);
	float ring_mask = 0.0;

	for (int i = 0; i < current_nb_impact_points; i++) {
		float t = time - impact_points[i].z;
		if (t < 0.0) { continue; }
		float impact_force = impact_points[i].w;
		vec2 impact_uv = impact_points[i].xy; // already screen UV
		vec2 diff = snapped_UV - impact_uv;
		float sy_f = max(screen_y_frag, 0.001);
		float sy_i = max(impact_uv.y, 0.001);
		vec2 world_diff = vec2(
			(snapped_UV.x - 0.5) / sy_f - (impact_uv.x - 0.5) / sy_i,
			1.0 / sy_f - 1.0 / sy_i
		);
		vec2 scaled_diff  = vec2(diff.x / ring_aspect_ratio, diff.y);
		vec2 scaled_world = vec2(world_diff.x / ring_aspect_ratio, world_diff.y);
		float dist = length(mix(scaled_diff, scaled_world, perspective_depth_range));
		float dist_euclid = length(scaled_diff);

		for (int j = 0; j < 5; j++) {
			if (j >= nb_rings) { break; }
			float tj = t - float(j) * ring_interval;
			if (tj < 0.0) { continue; }
			float rj = tj * ring_speed * impact_force;
			float signed_d = dist - rj;
			float fade_alpha = 1.0 - smoothstep(ring_hold_time, ring_hold_time + ring_fade_duration, tj);
			float ring = (1.0 - smoothstep(0.0, ring_width, abs(signed_d))) * fade_alpha * ring_brightness;
			ring_mask += ring;
			float wave = sin(signed_d * ring_distort_freq) * exp(-signed_d * signed_d * ring_distort_tightness);
			float interior_sd = max(0.0, -signed_d);
			wave += sin(interior_sd * ring_interior_freq) * exp(-interior_sd * ring_interior_decay) * ring_interior_strength;
			wave *= fade_alpha;
			distort_offset += (diff / (dist_euclid + 0.001)) * wave * ring_distort_strength;
		}
	}

	COLOR = vec4(
		clamp(distort_offset.x / (2.0 * DISTORT_ENCODE_MAX) + 0.5, 0.0, 1.0),
		clamp(distort_offset.y / (2.0 * DISTORT_ENCODE_MAX) + 0.5, 0.0, 1.0),
		clamp(ring_mask, 0.0, 1.0),
		1.0
	);
}
