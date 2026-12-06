// Glossy marble with a camera-facing circular "face": a photo, a built-in icon or the marble's number.
// The face is mapped from the direction (sphere centre -> pixel) in VIEW space, so it always faces
// the camera and stays upright and readable while the marble rolls. The circle is the mask.
Shader "MarbleRace/MarbleFace"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (1,1,1,1)
        _Smoothness ("Smoothness", Range(0,1)) = 0.85
        [Enum(Number,0,Photo,1,Icon,2)] _FaceMode ("Face Mode", Float) = 0
        _FaceTex ("Face Texture (photo or icon)", 2D) = "white" {}
        _DigitTex ("Digit Atlas (0-9)", 2D) = "black" {}
        _Number ("Number", Float) = 1
        _FaceAngle ("Face Size (deg from centre)", Range(20,80)) = 56
        _RingWidth ("Ring Width", Range(0,0.25)) = 0.09
        _RingColor ("Ring Color", Color) = (1,1,1,1)
        _GlyphColor ("Glyph Color", Color) = (1,1,1,1)
        _FaceBgColor ("Face Background (icon / number)", Color) = (0,0,0,0.25)
        _IconScale ("Icon Scale", Range(0.3,1)) = 0.72
        _FaceLightFloor ("Face Min Light", Range(0,1)) = 0.8
        _CenterOS ("Sphere Centre (object space)", Vector) = (0,0,0,0)
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor;
            float _Smoothness;
            float _FaceMode;
            float4 _FaceTex_ST;
            float4 _DigitTex_ST;
            float _Number;
            float _FaceAngle;
            float _RingWidth;
            float4 _RingColor;
            float4 _GlyphColor;
            float4 _FaceBgColor;
            float _IconScale;
            float _FaceLightFloor;
            float4 _CenterOS;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_FaceTex);  SAMPLER(sampler_FaceTex);
            TEXTURE2D(_DigitTex); SAMPLER(sampler_DigitTex);

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float3 centerWS   : TEXCOORD2;
            };

            Varyings vert (Attributes i)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.centerWS = TransformObjectToWorld(_CenterOS.xyz);   // mesh pivots are not always at the sphere centre
                return o;
            }

            // One digit cell (atlas cell = 128x192 with padding) drawn at origin o with size (w,h).
            float DigitAt (float2 uv, float2 o, float w, float h, int d)
            {
                float2 p = (uv - o) / float2(w, h);
                if (p.x < 0 || p.x > 1 || p.y < 0 || p.y > 1) return 0;
                return SAMPLE_TEXTURE2D_LOD(_DigitTex, sampler_DigitTex, float2((d + p.x) / 10.0, p.y), 0).a;
            }

            // Alpha of the number, uv in face space [0,1]^2. Two-digit numbers overlap their padded
            // cells so the digits sit close together.
            float NumberMask (float2 uv)
            {
                int n = clamp((int)round(_Number), 0, 99);
                const float aspect = 128.0 / 192.0;
                if (n < 10)
                {
                    float h1 = 0.68, w1 = h1 * aspect;
                    return DigitAt(uv, float2(0.5 - w1 * 0.5, 0.5 - h1 * 0.5), w1, h1, n);
                }
                float h = 0.6, w = h * aspect, stepX = w * 0.7;
                float x0 = 0.5 - (w + stepX) * 0.5, y0 = 0.5 - h * 0.5;
                return max(DigitAt(uv, float2(x0, y0), w, h, n / 10), DigitAt(uv, float2(x0 + stepX, y0), w, h, n % 10));
            }

            half4 frag (Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                float3 dirWS = normalize(i.positionWS - i.centerWS);
                float3 dirVS = mul((float3x3)UNITY_MATRIX_V, dirWS);   // +z points at the camera

                float sinA = sin(radians(_FaceAngle));
                float2 q = dirVS.xy / sinA;                              // unit disc = face
                float r = length(q);
                float front = step(0.0, dirVS.z);
                float aa = max(fwidth(r), 1e-4) * 1.5;

                float faceMask = front * (1.0 - smoothstep(1.0 - aa, 1.0, r));
                float ringMask = front * (1.0 - smoothstep(1.0 + _RingWidth - aa, 1.0 + _RingWidth, r)) * (1.0 - faceMask);
                float2 uv = q * 0.5 + 0.5;

                float3 faceCol;
                if (_FaceMode > 0.5 && _FaceMode < 1.5)          // photo
                {
                    faceCol = SAMPLE_TEXTURE2D(_FaceTex, sampler_FaceTex, uv).rgb;
                }
                else
                {
                    float glyph;
                    if (_FaceMode > 1.5)                          // icon, padded inside the circle
                        glyph = SAMPLE_TEXTURE2D(_FaceTex, sampler_FaceTex, (uv - 0.5) / _IconScale + 0.5).a
                              * step(abs((uv.x - 0.5) / _IconScale), 0.5) * step(abs((uv.y - 0.5) / _IconScale), 0.5);
                    else                                          // number
                        glyph = NumberMask(uv);
                    float3 bg = lerp(_BaseColor.rgb, _FaceBgColor.rgb, _FaceBgColor.a);
                    faceCol = lerp(bg, _GlyphColor.rgb, glyph);
                }

                float3 albedo = _BaseColor.rgb;
                albedo = lerp(albedo, _RingColor.rgb, ringMask);
                albedo = lerp(albedo, faceCol, faceMask);

                // lighting: main light (with shadows) + SH ambient + Blinn-Phong spec + soft rim
                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                Light light = GetMainLight(shadowCoord);
                float3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float ndl = saturate(dot(n, light.direction));
                float atten = light.shadowAttenuation * light.distanceAttenuation;
                float3 ambient = SampleSH(n);
                float3 diffuse = ambient + light.color * ndl * atten;
                // keep the face bright enough to read even on the shaded side
                float lum = dot(diffuse, float3(0.299, 0.587, 0.114));
                float3 faceDiffuse = diffuse * max(1.0, _FaceLightFloor / max(lum, 1e-3));
                diffuse = lerp(diffuse, faceDiffuse, faceMask);

                float3 h = normalize(light.direction + v);
                float specPow = exp2(_Smoothness * 10.0 + 1.0);
                float spec = pow(saturate(dot(n, h)), specPow) * _Smoothness * atten;
                float rim = pow(1.0 - saturate(dot(n, v)), 4.0) * 0.25;

                float3 col = albedo * diffuse + light.color * spec + rim * ambient;
                return half4(col, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };

            float4 vert (Attributes i) : SV_POSITION
            {
                float3 pws = TransformObjectToWorld(i.positionOS.xyz);
                float3 nws = TransformObjectToWorldNormal(i.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 ld = normalize(_LightPosition - pws);
                #else
                    float3 ld = _LightDirection;
                #endif
                float4 cs = TransformWorldToHClip(ApplyShadowBias(pws, nws, ld));
                #if UNITY_REVERSED_Z
                    cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return cs;
            }
            half4 frag () : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Attributes { float4 positionOS : POSITION; };
            float4 vert (Attributes i) : SV_POSITION { return TransformObjectToHClip(i.positionOS.xyz); }
            half frag () : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack Off
}
