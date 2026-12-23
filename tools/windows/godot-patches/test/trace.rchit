#version 460
#extension GL_EXT_ray_tracing : require
struct Payload { vec4 a; float b; };
layout(location = 0) rayPayloadInEXT Payload p;
hitAttributeEXT vec2 bary;
void main() { p.a = vec4(gl_HitTEXT, float(gl_InstanceCustomIndexEXT), float(gl_InstanceID), bary.x); p.b = bary.y; }
