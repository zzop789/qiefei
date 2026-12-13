class_name SlipstreamEffect
extends Node2D
const RING_COUNT: int = 6
const RING_PERIOD: float = 1.1
@export var max_radius_ratio: float = 0.3
const MAX_RING_ASPECT: float = 0.7
const RING_PERSPECTIVE_RATIO: float = 0.3
const VISUAL_DIST_FACTOR: float = 0.6
const VISUAL_DIST_FACTOR_FAR: float = 0.95
const RING_LINE_WIDTH: float = 2.0
const RING_SEGMENTS: int = 16
const RING_BASE_COLOR: Color = Color(0.7, 0.7, 0.7, 1.0)
const RING_PEAK_ALPHA: float = 1.0
const DIST_FADE_IN_RATE: float = 500.0
const DIST_FADE_OUT_RATE: float = 350.0
const HISTORY_DURATION: float = 1.4
const VERTICAL_SQUASH: float = 2.0
const MIN_SPREAD_RATIO: float = 0.35
var target_max_dist: float = 0.0
var stone_world_y: float = 0.0
var spread_ratio: float = 0.0
var _time: float = 0.0
var _visual_max_dist: float = 0.0
var _visual_spread_ratio: float = 0.0
var _was_active: bool = false
var _y_history: Array[Vector2] = []
func _ready() -> void:
	top_level = true
func _physics_process(delta: float) -> void:
	_time += delta
	_y_history.push_back(Vector2(_time, stone_world_y))
	while _y_history.size() > 0 and _y_history[0].x < _time - HISTORY_DURATION:
		_y_history.pop_front()
	if _visual_max_dist < target_max_dist:
		_visual_max_dist = minf(_visual_max_dist + DIST_FADE_IN_RATE * delta, target_max_dist)
	elif _visual_max_dist > target_max_dist:
		_visual_max_dist = maxf(_visual_max_dist - DIST_FADE_OUT_RATE * delta, 0.0)
	_visual_spread_ratio = lerpf(_visual_spread_ratio, spread_ratio, minf(8.0 * delta, 1.0))
	var active: bool = _visual_max_dist > 0.5
	if active or _was_active:
		queue_redraw()
	_was_active = active
func _draw() -> void:
	if _visual_max_dist < 0.5:
		return
	var effective_spread: float = maxf(_visual_spread_ratio, MIN_SPREAD_RATIO)
	for i: int in range(RING_COUNT):
		var phase: float = float(i) / float(RING_COUNT)
		var t: float = fmod(_time / RING_PERIOD + phase, 1.0)
		var dist: float = _visual_max_dist * (1.0 - t)
		if dist < 3.0:
			continue
		var t_spread: float = (effective_spread - MIN_SPREAD_RATIO) / (1.0 - MIN_SPREAD_RATIO)
		var dist_factor: float = lerpf(VISUAL_DIST_FACTOR, VISUAL_DIST_FACTOR_FAR, t_spread)
		var drawn_dist: float = dist * dist_factor * effective_spread
		var radius_y: float = minf(dist * max_radius_ratio, drawn_dist * MAX_RING_ASPECT)
		var radius_x: float = radius_y * RING_PERSPECTIVE_RATIO
		var history_time: float = _time - (1.0 - t) * RING_PERIOD
		var y_offset: float = (_sample_history_y(history_time) - stone_world_y) / VERTICAL_SQUASH * effective_spread
		var alpha: float = smoothstep(0.0, 0.2, t) * (1.0 - smoothstep(0.6, 1.0, t))
		var color: Color = RING_BASE_COLOR
		color.a = alpha * RING_PEAK_ALPHA
		_draw_ellipse(Vector2(-drawn_dist, y_offset), radius_x, radius_y, color)
func _sample_history_y(query_time: float) -> float:
	if _y_history.is_empty():
		return stone_world_y
	if query_time <= _y_history[0].x:
		return _y_history[0].y
	var last: int = _y_history.size() - 1
	if query_time >= _y_history[last].x:
		return _y_history[last].y
	for j: int in range(last):
		if _y_history[j].x <= query_time and _y_history[j + 1].x > query_time:
			var t_interp: float = (query_time - _y_history[j].x) / (_y_history[j + 1].x - _y_history[j].x)
			return lerpf(_y_history[j].y, _y_history[j + 1].y, t_interp)
	return stone_world_y
func _draw_ellipse(center: Vector2, rx: float, ry: float, color: Color) -> void:
	var points: PackedVector2Array = PackedVector2Array()
	for i: int in range(RING_SEGMENTS + 1):
		var angle: float = TAU * float(i) / float(RING_SEGMENTS)
		points.append(center + Vector2(rx * cos(angle), ry * sin(angle)))
	draw_polyline(points, color, RING_LINE_WIDTH, false)
