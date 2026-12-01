Shader "Workshop/Survey Radar"
{
    Properties
    {
        [PerRendererData] _MainTex ("UI texture", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            struct Attributes { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Interpolators { float4 position : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            float4 _RadarView; // world offset XZ, range in metres, face radius in dial coordinates
            float4 _Bands[6];  // biome fill and outer radius in metres
            float4 _Borders[6];
            float4 _Sweep;     // unit heading, motion enabled, meteor acquisition progress

            Interpolators vert(Attributes v)
            {
                Interpolators o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }

            // Work in signed distances. The derivative gives the size of one real display pixel,
            // independent of CanvasScaler, world range, render resolution or device DPI.
            float coverage(float d, float aa) { return 1.0 - smoothstep(-aa, aa, d); }
            float lineCoverage(float distance, float halfWidth, float aa)
            {
                return coverage(abs(distance) - halfWidth, aa);
            }

            float4 drawMap(float2 p)
            {
                float radius = length(p);
                float aa = max(fwidth(radius) * 0.65, 0.00015);
                float face = _RadarView.w;
                float2 world = _RadarView.xy + p * (_RadarView.z / face);
                float distanceFromBase = length(world);
                float groundAA = max(fwidth(distanceFromBase) * 0.65, 0.001);
                float metresPerUnit = _RadarView.z / face;
                float3 ground = float3(0.083, 0.110, 0.108);
                float borderWidth = max(metresPerUnit * 0.005, groundAA * 0.72);
                // Paint the outer discs first, then their contours; an outside boundary stays
                // visible on both sides when adjacent biomes have very different tints.
                [unroll] for (int i = 5; i >= 0; --i)
                {
                    float d = distanceFromBase - _Bands[i].w;
                    ground = lerp(ground, _Bands[i].rgb, coverage(d, groundAA));
                }
                [unroll] for (int j = 0; j < 6; ++j)
                {
                    float stroke = lineCoverage(distanceFromBase - _Bands[j].w, borderWidth, groundAA);
                    ground = lerp(ground, _Borders[j].rgb, stroke * _Borders[j].a);
                }

                float3 mist = float3(0.65, 0.80, 0.71);
                float axis = lineCoverage(min(abs(p.x), abs(p.y)), 0.0017, aa);
                float midring = lineCoverage(radius - face * 0.5, 0.0024, aa);
                ground = lerp(ground, mist, 0.095 * max(axis, midring));
                ground *= 1.04 - 0.11 * smoothstep(0.36, face, radius);

                float2 normal = p / max(radius, 0.0001);
                float alignment = dot(normal, _Sweep.xy);
                float side = normal.x * _Sweep.y - normal.y * _Sweep.x;
                float trail = smoothstep(0.91, 1.0, alignment) * (1.0 - smoothstep(-0.015, 0.015, side));
                float beam = lineCoverage(side * radius, 0.0018, aa) * step(0, alignment);
                ground += float3(0.18, 0.34, 0.23) * (trail * 0.17 + beam * 0.22) *
                          smoothstep(0.04, 0.42, radius) * _Sweep.z;

                float3 dial = float3(0.105, 0.139, 0.126);
                float3 color = lerp(dial, ground, coverage(radius - face, aa));
                color = lerp(color, mist, lineCoverage(radius - face, 0.0040, aa) * 0.64);
                // Equal angular spacing; line widths and antialiasing are evaluated in dial space.
                const float pi = 3.14159265;
                float angle = atan2(p.x, p.y);
                float stepAngle = 2.0 * pi / 48.0;
                float index = floor(angle / stepAngle + 0.5);
                float tickDistance = abs(sin(angle - index * stepAngle)) * radius;
                float major = 1.0 - step(0.1, abs(index - 4.0 * floor(index / 4.0 + 0.5)));
                float tickStart = lerp(0.891, 0.860, major);
                float tick = lineCoverage(tickDistance, lerp(0.0023, 0.0047, major), aa) *
                             smoothstep(tickStart-aa, tickStart+aa, radius) * coverage(radius-0.922, aa);
                // Reserve the twelve-o'clock position for the north label.
                tick *= step(0.1, abs(index));
                color = lerp(color, float3(0.86, 0.87, 0.77), tick * lerp(0.44, 0.86, major));
                color = lerp(color, float3(0.75, 0.75, 0.61), lineCoverage(radius-0.957, 0.0039, aa) * 0.64);
                return float4(color, coverage(radius-0.979, aa) * 0.97);
            }

            float cross2(float2 a, float2 b) { return a.x*b.y - a.y*b.x; }
            float segmentDistance(float2 p, float2 a, float2 b)
            {
                float2 ba = b-a;
                return length(p-a-ba*saturate(dot(p-a,ba)/dot(ba,ba)));
            }
            float triangleDistance(float2 p, float2 a, float2 b, float2 c)
            {
                float e0 = cross2(b-a,p-a), e1 = cross2(c-b,p-b), e2 = cross2(a-c,p-c);
                float dist = min(segmentDistance(p,a,b), min(segmentDistance(p,b,c),segmentDistance(p,c,a)));
                return min(e0,min(e1,e2)) >= 0 || max(e0,max(e1,e2)) <= 0 ? -dist : dist;
            }
            float boxDistance(float2 p, float2 halfExtent)
            {
                float2 q = abs(p) - halfExtent;
                return length(max(q,0.0)) + min(max(q.x,q.y),0.0);
            }

            float symbolDistance(float2 p, int kind)
            {
                if (kind == 1) // Heading arrow with a notched tail
                {
                    float outer = triangleDistance(p, float2(0,0.88), float2(-0.65,-0.65), float2(0.65,-0.65));
                    float notch = triangleDistance(p, float2(0,-0.27), float2(-0.70,-0.72), float2(0.70,-0.72));
                    return max(outer,-notch);
                }
                if (kind == 2) // Workshop roof and doorway
                {
                    float roof = triangleDistance(p,float2(-0.78,0.03),float2(0,0.75),float2(0.78,0.03));
                    float body = boxDistance(p-float2(0,-0.19),float2(0.53,0.42));
                    float door = boxDistance(p-float2(0,-0.54),float2(0.17,0.32));
                    return max(min(roof,body),-door);
                }
                if (kind == 3) // Open diamond with a fixed centre pin
                {
                    float diamond = (abs(p.x)+abs(p.y)-0.66)*0.707107;
                    return min(abs(diamond)-0.103, length(p)-0.103);
                }
                if (kind == 4) // Relay mast and transmission bars
                {
                    float stem = segmentDistance(p,float2(0,-0.65),float2(0,0.18))-0.11;
                    float arms = segmentDistance(float2(abs(p.x),p.y),float2(0.14,0.02),float2(0.54,0.44))-0.10;
                    return min(min(stem,arms),length(p-float2(0,0.44))-0.18);
                }
                if (kind == 5) // Twin rotors and fuselage
                {
                    float2 mirrored = float2(abs(p.x),p.y);
                    float rotor = length(mirrored-float2(0.44,0.12))-0.23;
                    float wing = boxDistance(p-float2(0,0.09),float2(0.48,0.11));
                    float body = boxDistance(p-float2(0,-0.06),float2(0.17,0.33));
                    return min(rotor,min(wing,body));
                }
                if (kind == 6) // Meteor core with diagonal streak
                {
                    float core = length(p-float2(-0.22,-0.22))-0.36;
                    float tail = triangleDistance(p,float2(-0.4,0.0),float2(0.73,0.76),float2(0.07,-0.4));
                    float streak = segmentDistance(p,float2(-0.57,0.25),float2(-0.12,0.69))-0.058;
                    return min(min(core,tail),streak);
                }
                return triangleDistance(p,float2(0,0.75),float2(-0.65,-0.26),float2(0.65,-0.26));
            }

            float4 frag(Interpolators input) : SV_Target
            {
                int kind = (int)floor((input.uv.x+0.25)*0.5);
                float2 p = (input.uv-float2(kind*2.0,0.0))*2.0-1.0;
                if (kind == 0) return drawMap(p) * input.color;
                float d = symbolDistance(p,kind);
                float aa = max(fwidth(d)*0.66,0.001);
                float fill = coverage(d,aa);
                float alpha = coverage(d - 0.11,aa);
                float3 color = lerp(float3(0.05,0.09,0.08),input.color.rgb,fill);
                if (kind == 6 && _Sweep.z > 0 && _Sweep.w < 1)
                {
                    float radial = length(p);
                    float halo = lineCoverage(radial-lerp(0.53,0.90,_Sweep.w),0.04,max(fwidth(radial)*0.65,0.001));
                    halo *= (1.0-_Sweep.w)*0.65;
                    color = lerp(color,input.color.rgb,halo);
                    alpha = max(alpha,halo);
                }
                return float4(color,alpha*input.color.a);
            }
            ENDCG
        }
    }
}
