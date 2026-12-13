shader_type canvas_item;

uniform sampler2D screen_texture : filter_nearest;

uniform float water_line : hint_range(0.0, 1.0) = 0.5; // vertical UV position of the water surface (per-band)

uniform vec4 tint_color : source_color = vec4(0.6, 0.8, 1.0, 1.0);
uniform float tint_mult_strength : hint_range(0.0, 1.0) = 0.5;  // multiplicative: tints bright areas, preserves detail
uniform float tint_lerp_strength : hint_range(0.0, 1.0) = 0.1; // lerp: adds base color even to dark areas
uniform float floor_brightness : hint_range(0.0, 1.0) = 0.1;   // minimum luminosity (simulates ambient sky light)
// 0.0 = full colour, 1.0 = greyscale. Tune to reduce visual noise without touching tint.
const float reflection_desaturation = 0.2;

// Ripple distortion + ring brightness, pre-computed once per frame by ripple_pass.gdshader.
// R/G = distort_offset encoded in [0,1]; B = ring_mask.
uniform sampler2D ripple_texture : filter_nearest;
// Must match DISTORT_ENCODE_MAX in ripple_pass.gdshader.
const float DISTORT_ENCODE_MAX = 0.15;

// Perspective model used for sparkle parallax only (ring perspective is in ripple_pass).
const float perspective_depth_range = 0.8;
const float perspective_cam_dist    = 2.0;

// Together these map sprite UV.y [0,1] to absolute screen-normalised Y [0,1]:
//   screen_y = sprite_uv_offset_y + UV.y * sprite_uv_scale_y
// Set per-band from GDScript based on the sprite's actual screen rect.
uniform float sprite_uv_offset_y = 0.0;
uniform float sprite_uv_scale_y : hint_range(0.0, 2.0) = 1.0;

// Ambient wave distortion (permanent low-frequency noise on the reflection UV)
uniform sampler2D noise_texture : repeat_enable;
const float ambient_distort_strength = 0.01;  // UV offset amplitude
const float ambient_distort_speed = 0.05;     // animation speed
const vec2  ambient_distort_direction = vec2(3.0, 0.0); // animation scroll direction
const int   ambient_distort_tiling = 7;       // vertical UV tiling of the noise

// Sparkles (high-frequency noise thresholded to white flickers)
uniform sampler2D noise_flickering : repeat_enable;
const float sparkle_stretch_x = 0.5;          // horizontal UV stretch of the sparkle noise (streak length)
const float sparkle_threshold = 0.145;        // fraction of noise that becomes a sparkle
const float sparkle_brightness = 1.0;         // intensity of the sparkle highlight
const vec3  sparkle_color = vec3(0.4); // tint of sparkles; vec3(1,1,1) = white
// Normalised world X of the camera centre (camera_world_x / viewport_width).
// Shifts the sparkle UV so sparkles stay fixed in world space when the camera moves.
global uniform float camera_uv_x;

void fragment() {
	// Snap Y in screen space so all 3×3 physical pixels of one game pixel run identical math,
	// regardless of sprite height. X is snapped in sprite-UV space (full width always = 640 px).
	const vec2 GAME_RES = vec2(640.0, 360.0);
	float screen_y_raw = sprite_uv_offset_y + UV.y * sprite_uv_scale_y;
	float snapped_screen_y = (floor(screen_y_raw * GAME_RES.y) + 0.5) / GAME_RES.y;
	vec2 snapped_UV = vec2(
		(floor(UV.x * GAME_RES.x) + 0.5) / GAME_RES.x,
		(snapped_screen_y - sprite_uv_offset_y) / max(sprite_uv_scale_y, 0.001)
	);

	vec2 uv = snapped_UV;

	// vertical mirror around the water line
	uv.y = water_line * 2.0 - uv.y;

	// distort_offset accumulates all UV distortions (ambient + ripples) in screen UV space.
	// It is applied to the sparkle texture so sparkles warp with the water surface.
	vec2 distort_offset = vec2(0.0);

	// Ambient distortion: animated noise offsets the reflection UV continuously.
	vec2 noise_uv = vec2(uv.x, uv.y * float(ambient_distort_tiling));
	float ambient_noise = texture(noise_texture, noise_uv + TIME * ambient_distort_speed * ambient_distort_direction).x;
	ambient_noise = (ambient_noise - 0.5) * 2.0 * ambient_distort_strength;
	uv.x += ambient_noise;
	distort_offset.x += ambient_noise;

	// screen_y_frag: absolute screen-normalised Y, used for sparkle parallax and ripple lookup.
	float screen_y_frag = snapped_screen_y;

	// Sample pre-computed ripple pass (computed once for the full screen in ripple_pass.gdshader,
	// shared across all 8 water-band shaders). RG = encoded distortion, B = ring brightness.
	vec4 ripple_data = texture(ripple_texture, clamp(vec2(snapped_UV.x, screen_y_frag), vec2(0.0), vec2(1.0)));
	vec2 ripple_distort = (ripple_data.rg - vec2(0.5)) * (2.0 * DISTORT_ENCODE_MAX);
	float ring_mask = ripple_data.b;
	uv += ripple_distort;
	distort_offset += ripple_distort;

	vec4 reflect_color = texture(screen_texture, vec2(uv.x, uv.y));

	float luma = dot(reflect_color.rgb, vec3(0.299, 0.587, 0.114));
	reflect_color.rgb = mix(reflect_color.rgb, vec3(luma), reflection_desaturation);

	// teinte — lift blacks, then multiplicative (preserves detail), then lerp (base color for dark areas)
	vec3 lifted = max(reflect_color.rgb, vec3(floor_brightness));
	vec3 after_mult = mix(lifted, lifted * tint_color.rgb, tint_mult_strength);
	vec3 tinted = mix(after_mult, tint_color.rgb, tint_lerp_strength);

	tinted += vec3(1.0) * ring_mask;

	// Sparkles: threshold a second noise texture to produce animated white flickers.
	// UV uses snapped_UV (not reflected) so sparkles sit on the water surface, not the image.
	// Depth-based parallax: sparkles near the horizon (screen_y≈0) barely scroll when the camera moves;
	// sparkles near the viewer (screen_y≈1) scroll at full camera speed.
	// Derived from the same inverse depth model as the rings:
	//   parallax_factor(y) = y*(depth_range+cam_dist) / (y*depth_range + cam_dist)
	//   → 0 at y=0 (far), 1 at y=1 (close)
	// Uses screen_y_frag (screen-normalised Y) for consistency across bands.
	float total_depth = perspective_depth_range + perspective_cam_dist;
	float screen_y_frag_sparkles = max(screen_y_frag - 0.3, 0.0);
	float parallax_factor = screen_y_frag_sparkles * total_depth / max(screen_y_frag_sparkles * perspective_depth_range + perspective_cam_dist, 0.001);
	// Each screen row reads its own pseudo-random line of the noise. Stepping through the noise
	// with the band's UV.y at a fixed stride lined sparkles up in vertical columns, and restarted
	// the pattern at every band edge.
	float world_x = snapped_UV.x + (camera_uv_x - 0.5) * parallax_factor + distort_offset.x;
	float sparkle_row = floor((screen_y_frag + distort_offset.y) * GAME_RES.y);
	float row_hash = fract(sin(sparkle_row * 12.9898) * 43758.5453);
	vec4 sparkle_sample = texture(noise_flickering, vec2(world_x * sparkle_stretch_x + row_hash * 7.0, row_hash));
	float sparkle = (sparkle_sample.x < sparkle_threshold) ? sparkle_brightness : 0.0;
	tinted += sparkle_color * sparkle;

	COLOR = vec4(tinted, reflect_color.a);
}
