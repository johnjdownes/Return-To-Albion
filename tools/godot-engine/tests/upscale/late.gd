extends CompositorEffect
# Paints a green strip on the picture after upscaling, and prints what it was given whenever that changes.
var last := ""
var shader := RID()
var pipe := RID()
func _render_callback(type: int, data: RenderData) -> void:
	var b := data.get_render_scene_buffers() as RenderSceneBuffersRD
	var up := b.has_texture("render_buffers", "color_upscaled")
	var target := b.get_texture("render_buffers", "color_upscaled") if up else b.get_color_texture()
	var rd := RenderingServer.get_rendering_device(); var f := rd.texture_get_format(target)
	var what := "type %d upscaled=%s picture %dx%d depth %s target %s" % [type, up, f.width, f.height, b.get_internal_size(), b.get_target_size()]
	if what != last: print(what); last = what
	if shader == RID():
		var src := RDShaderSource.new()
		src.source_compute = "#version 450\nlayout(local_size_x=8,local_size_y=8) in; layout(rgba16f,set=0,binding=0) uniform image2D i; void main(){ ivec2 p=ivec2(gl_GlobalInvocationID.xy); if(p.y<imageSize(i).y/4) imageStore(i,p,vec4(0,1,0,1)); }"
		shader = rd.shader_create_from_spirv(rd.shader_compile_spirv_from_source(src)); pipe = rd.compute_pipeline_create(shader)
	var u := RDUniform.new(); u.uniform_type = RenderingDevice.UNIFORM_TYPE_IMAGE; u.binding = 0; u.add_id(target)
	var list := rd.compute_list_begin(); rd.compute_list_bind_compute_pipeline(list, pipe)
	rd.compute_list_bind_uniform_set(list, UniformSetCacheRD.get_cache(shader, 0, [u]), 0)
	rd.compute_list_dispatch(list, (f.width + 7) / 8, (f.height + 7) / 8, 1); rd.compute_list_end()
