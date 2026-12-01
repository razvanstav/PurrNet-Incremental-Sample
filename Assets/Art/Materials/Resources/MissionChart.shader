Shader "Workshop/Expedition chart"
{
    Properties { [PerRendererData] _MainTex ("UI texture", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" }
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

            struct Vertex { float4 position : POSITION; float2 uv : TEXCOORD0; };
            struct Surface { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };
            float4 _ChartBands[6];  // Biome colour and actual outer radius.
            float4 _View;           // Chart centre relative to base, metres per UI unit, highlighted chapter.
            float4 _Chart;          // Width, height, grid spacing, accessible radius.
            float4 _Robot;          // Local chart position and heading.
            float4 _Destination;    // Local chart position, visibility, optional branch.
            float4 _Secondary;

            Surface vert(Vertex v)
            {
                Surface o;
                o.position = UnityObjectToClipPos(v.position);
                o.uv = v.uv;
                return o;
            }

            float fill(float d, float aa) { return 1 - smoothstep(-aa, aa, d); }
            float stroke(float d, float width, float aa) { return fill(abs(d) - width, aa); }
            float gridLine(float2 world, float cell, float units, float aa)
            {
                float2 d = abs(frac(world / cell + .5) - .5) * cell / units;
                return fill(min(d.x, d.y) - .5, aa);
            }
            float box(float2 p, float2 halfSize)
            {
                float2 d = abs(p) - halfSize;
                return length(max(d, 0)) + min(max(d.x, d.y), 0);
            }
            float tri(float2 p, float2 a, float2 b, float2 c)
            {
                float2 ab=b-a, bc=c-b, ca=a-c;
                float2 ap=p-a, bp=p-b, cp=p-c;
                float signEdge = sign(ab.x*ca.y-ab.y*ca.x);
                float2 x=ap-ab*saturate(dot(ap,ab)/dot(ab,ab));
                float2 y=bp-bc*saturate(dot(bp,bc)/dot(bc,bc));
                float2 z=cp-ca*saturate(dot(cp,ca)/dot(ca,ca));
                float2 d=min(min(float2(dot(x,x),signEdge*(ap.x*ab.y-ap.y*ab.x)),
                                  float2(dot(y,y),signEdge*(bp.x*bc.y-bp.y*bc.x))),
                                  float2(dot(z,z),signEdge*(cp.x*ca.y-cp.y*ca.x)));
                return -sqrt(d.x)*sign(d.y);
            }
            float3 pin(float3 color, float2 p, float3 ink, float aa, float size)
            {
                float diamond = (abs(p.x) + abs(p.y) - size) * .7071;
                color = lerp(color, float3(.08,.13,.14), fill(diamond-2, aa));
                color = lerp(color, ink, stroke(diamond, 1.65, aa));
                return lerp(color, ink, fill(length(p) - 2, aa));
            }

            float4 frag(Surface i) : SV_Target
            {
                float2 p = (i.uv - .5) * _Chart.xy;
                float aa = max(.32, max(fwidth(p.x),fwidth(p.y)) * .62);
                float units = max(_View.z, .001);
                float2 world = _View.xy + p * units;
                float radius = length(world);
                float3 color = float3(.074,.10,.099);
                [unroll] for (int r = 5; r >= 0; --r)
                {
                    float band = fill((radius-_ChartBands[r].w) / units, aa);
                    float hi = 1 - step(.25,abs(_View.w - (r+1)));
                    color = lerp(color, _ChartBands[r].rgb + hi * float3(.075,.085,.055), band);
                }
                float locked = smoothstep(-1,1,(radius - _Chart.w) / units);
                float hatch = stroke((frac((p.x+p.y)/13)-.5)*13,.6,aa);
                color = lerp(color,color*.78+float3(.02,.015,.025)+hatch*.029,locked);
                color = lerp(color,float3(.60,.71,.62),.095*gridLine(world,_Chart.z,units,aa));
                [unroll] for (int border = 0; border < 6; ++border)
                {
                    float edge = (radius-_ChartBands[border].w) / units;
                    float hi = 1 - step(.25,abs(_View.w - (border+1)));
                    color = lerp(color,float3(.74,.77,.59),stroke(edge,.72+.45*hi,aa)*(.32+.39*hi));
                }
                float3 honey = float3(1,.79,.43);
                float3 blue = float3(.76,.87,1);
                float3 amber = float3(.98,.70,.46);
                float3 ink = float3(.073,.113,.11);
                float3 destinationColor = lerp(blue,amber,_Destination.w);
                float2 home = p + _View.xy / units;
                float station = min(box(home - float2(0,-1),float2(5,4)),
                    tri(home,float2(-7,1),float2(0,7),float2(7,1)));
                station = max(station,-box(home-float2(0,-4),float2(1.7,2.4)));
                color = lerp(color,ink,fill(station-1.6,aa));
                color = lerp(color,honey,fill(station,aa));
                if (_Secondary.z > .5)
                    color=pin(color,p-_Secondary.xy,lerp(amber,blue,_Destination.w),aa,6.2);
                if (_Destination.z > .5)
                {
                    float2 route = _Destination.xy-_Robot.xy;
                    float len=max(.01,length(route));
                    float2 dir=route/len;
                    float2 rel=p-_Robot.xy;
                    float along=dot(rel,dir);
                    float across=abs(rel.x*dir.y-rel.y*dir.x);
                    float dash=stroke((frac(along/11)-.5)*11,2.9,aa);
                    float bounded=smoothstep(8,13,along)*(1-smoothstep(len-15,len-10,along));
                    color=lerp(color,destinationColor,fill(across-1,aa)*dash*bounded*.84);
                    color=pin(color,p-_Destination.xy,destinationColor,aa,10.8);
                }
                float2 heading = normalize(_Robot.zw + float2(0, .0001));
                float2 rel = p - _Robot.xy;
                float2 pilot = float2(dot(rel,float2(heading.y,-heading.x)),dot(rel,heading));
                float arrow=tri(pilot,float2(0,9),float2(-6,-6),float2(6,-6));
                arrow=max(arrow,-tri(pilot,float2(0,-2.5),float2(-6,-7.2),float2(6,-7.2)));
                color = lerp(color,ink,fill(arrow-1.8,aa));
                color = lerp(color,float3(.64,.92,.72),fill(arrow,aa));
                return float4(color,1);
            }
            ENDCG
        }
    }
}
