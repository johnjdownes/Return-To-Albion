#version 460
#extension GL_EXT_ray_tracing : require
struct Payload { vec4 a; float b; };
layout(location = 0) rayPayloadInEXT Payload p;
void main() { p.a = vec4(-1.0); p.b = -1.0; }
