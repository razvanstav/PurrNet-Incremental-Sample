Shader "Workshop/Vacuum Beam"
{
    Properties
    {
        [HideInInspector] _Field ("Range, angle, waves, opacity", Vector) = (8,.4,3,1)
        [HideInInspector] _Foot ("Ground origin", Vector) = (0,0,0,0)
        [HideInInspector] _Tip ("Laser tip", Vector) = (0,0,8,0)
        [HideInInspector] _Motion ("Phase, contact, motion", Vector) = (0,0,1,0)
        [HideInInspector] _ContactTint ("Resource tint", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent+5" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
        Cull Off
        ZWrite Off
        ZTest LEqual
        Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float4 _Field, _Foot, _Tip, _Motion;
            half4 _ContactTint;

            struct Attributes { float4 vertex : POSITION; };
            struct Varyings { float4 position : SV_POSITION; float3 param : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float s = v.vertex.x;
                float u = v.vertex.y;
                float kind = v.vertex.z;
                float4 viewPos;
                if (kind < .5)
                {
                    float a = u * _Field.y;
                    float3 localPos = s * (_Foot.xyz + float3(sin(a), 0, cos(a)) * _Field.x);
                    localPos.y += .10 * (4 * s * (1 - s));
                    viewPos = mul(UNITY_MATRIX_MV, float4(localPos, 1));
                }
                else
                {
                    float4 muzzle = mul(UNITY_MATRIX_MV, float4(0, 0, 0, 1));
                    float4 tip = mul(UNITY_MATRIX_MV, float4(_Tip.xyz, 1));
                    if (kind < 1.5)
                    {
                        // Extrude in view space so the hairline stays visible at oblique camera angles.
                        float2 axis = tip.xy - muzzle.xy;
                        float2 across = float2(-axis.y, axis.x) * rsqrt(max(dot(axis, axis), .00001));
                        float width = lerp(.19, .13 + .045 * _Motion.y, s);
                        viewPos = lerp(muzzle, tip, s);
                        viewPos.xy += across * (u * width);
                    }
                    else
                    {
                        bool atTip = kind > 2.5;
                        viewPos = atTip ? tip : muzzle;
                        float radius = atTip ? lerp(.17, .36, _Motion.y) : .28;
                        viewPos.xy += radius * float2(2 * s - 1, u);
                        viewPos.z += .035;
                    }
                }
                o.position = mul(UNITY_MATRIX_P, viewPos);
                o.param = v.vertex.xyz;
                return o;
            }

            // Integrate a narrow band over its projected pixel footprint as it moves.
            float band(float distanceToCentre, float radius, float pixelWidth)
            {
                float aa = max(pixelWidth * .6, .0001);
                return (1 - smoothstep(max(0, radius - aa), radius + aa, abs(distanceToCentre)))
                    * min(1, radius / aa);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float s = i.param.x;
                float u = i.param.y;
                float kind = i.param.z;
                half3 mint = half3(.29, 1.00, .78);
                half3 ivory = half3(1.52, 1.45, 1.11);
                half3 pigment;
                float opacity;
                if (kind < .5)
                {
                    float radial = s * _Field.z + _Motion.x;
                    float crest = abs(frac(radial + .5) - .5);
                    float wave = band(crest, .034, fwidth(radial));
                    float wake = 1 - smoothstep(0, .13, crest);
                    float angle = abs(u);
                    float envelope = smoothstep(.055, .20, s) * (1 - smoothstep(.91, 1, s))
                        * (1 - smoothstep(.83, .985, angle));
                    // Twin curved threads and a fine crest leave open ground between the return waves.
                    float track = .70 - .21 * s * s;
                    float seam = angle - track;
                    float filament = band(seam, .012, fwidth(seam));
                    float across = .40 + .60 * smoothstep(.05, .61, angle);
                    opacity = envelope * (across * (.36 * wave + .115 * wake) + filament * (.12 + .14 * wake));
                    pigment = lerp(mint, half3(.77, 1.16, .91), wave * .6);
                }
                else if (kind < 1.5)
                {
                    float lateral = abs(u);
                    float core = band(lateral, .19, fwidth(u));
                    float sheath = exp2(-9 * lateral * lateral) * (1 - smoothstep(.8, 1, lateral));
                    float packet = abs(frac(s * 2 + _Motion.x + .5) - .5);
                    float glint = (1 - smoothstep(.012, .15, packet)) * _Motion.z;
                    float taper = lerp(1 - .63 * smoothstep(.69, 1, s), 1, _Motion.y);
                    opacity = taper * saturate(.80 * core + sheath * (.34 + .20 * glint));
                    pigment = lerp(mint, ivory, core * (.84 + .16 * glint));
                }
                else
                {
                    float radius = length(float2(2 * s - 1, u));
                    float glow = exp2(-7 * radius * radius) * (1 - smoothstep(.75, 1, radius));
                    float centre = 1 - smoothstep(.03, .32, radius);
                    bool atTip = kind > 2.5;
                    float strength = atTip ? lerp(.28, 1, _Motion.y) : 1;
                    opacity = strength * saturate(.62 * glow + .51 * centre);
                    pigment = lerp(atTip ? lerp(mint, _ContactTint.rgb, .52 * _Motion.y) : mint, ivory, centre);
                }
                opacity *= _Field.w;
                return half4(pigment * opacity, opacity);
            }
            ENDCG
        }
    }
    Fallback Off
}
