// Gemeinsames für alle Wetter-Shader. Orte sind Weltorte (die Insel steht bei 0,0,0), Farben in Nits.
#ifndef INSEL_WETTER
#define INSEL_WETTER
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
#include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"
struct A { float3 p : POSITION; float2 e : TEXCOORD0; float4 a : TEXCOORD1; float4 b : TEXCOORD2; UNITY_VERTEX_INPUT_INSTANCE_ID };
struct V { float4 cs : SV_Position; float3 ws : TEXCOORD0; float2 uv : TEXCOORD1; float4 l : TEXCOORD2; float4 m : TEXCOORD3; float4 n : TEXCOORD4; UNITY_VERTEX_OUTPUT_STEREO }; // ws = Weltort
float2 dreh(float2 v, float w) { float s, c; sincos(w, s, c); return float2(v.x * c - v.y * s, v.x * s + v.y * c); }
float zufall(float2 p) { float3 q = frac(float3(p.xyx) * .1031); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }
float3 rechts() { return UNITY_MATRIX_V[0].xyz; }
float3 hoch() { return UNITY_MATRIX_V[1].xyz; }
void setze(inout V o, float3 ws) { o.ws = ws; o.cs = TransformWorldToHClip(GetCameraRelativePositionWS(ws)); }
/// 1, wenn der Blick durch diesen Ort auf das Brett fällt
float ueberBrett(float3 ws) { float3 k = _WorldSpaceCameraPos, d = ws - k; if (d.y > -.01) return 0; float3 q = k + d * ((.2 - k.y) / d.y); return smoothstep(8.4, 6.0, length(q.xz)); }
/// Abstand zur Tiefe dahinter, weich von 0 bis 1
float weich(V i, float w) { return saturate((LinearEyeDepth(LoadCameraDepth(i.cs.xy), _ZBufferParams) - i.cs.w) / w); }
#endif
