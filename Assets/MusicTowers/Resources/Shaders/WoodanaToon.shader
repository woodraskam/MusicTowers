// Woodana cel shader (URP 17 / Unity 6), ported from the VandalTech toon shader without its face-shading block.
// Two-tone ramp from the main light (with crisp cast shadows), tinted shade colour, rim light,
// optional emission, and an inverted-hull outline whose width is constant on screen.
// The outline needs smooth (welded) normals. Meshes with hard edges (the procedural sword) can store smoothed
// normals in UV3 and set _OutlineNormalsUV3 to 1 so the hull does not split at the edges.
Shader "Woodana/Toon"
{
    Properties
    {
        [MainTexture] _BaseMap ("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor ("Base Color", Color) = (1, 1, 1, 1)

        [Header(Cel Shading)]
        _ShadeColor ("Shade Tint (multiplies base)", Color) = (0.74, 0.66, 0.74, 1)
        _ShadeThreshold ("Shade Threshold", Range(0, 1)) = 0.48
        _ShadeSoftness ("Shade Edge Softness", Range(0.001, 0.3)) = 0.02
        _ShadowReceive ("Receive Cast Shadows", Range(0, 1)) = 1
        _ShadowLightOffset ("Shadow Lookup Toward Light (m)", Range(0, 1)) = 0
        _AmbientStrength ("Ambient (SH) Lift", Range(0, 1)) = 0.12
        _LightColorInfluence ("Light Colour Influence", Range(0, 1)) = 0.6

        [Header(Rim)]
        _RimColor ("Rim Color", Color) = (1, 0.95, 0.88, 1)
        _RimStrength ("Rim Strength", Range(0, 1)) = 0.18
        _RimThreshold ("Rim Width", Range(0, 1)) = 0.74
        _RimSoftness ("Rim Softness", Range(0.001, 0.3)) = 0.03


        [Header(Emission)]
        [HDR] _EmissionColor ("Emission", Color) = (0, 0, 0, 1)
        [NoScaleOffset] _EmissionMap ("Emission Mask (R, base UVs)", 2D) = "white" {}

        [Header(Outline)]
        _OutlineColor ("Outline Color", Color) = (0.16, 0.10, 0.08, 1)
        _OutlineBaseTint ("Outline Takes Base Colour", Range(0, 1)) = 0.3
        _OutlineWidth ("Outline Width (px at 1080p)", Range(0, 8)) = 2.2
        _OutlineRefDistance ("Outline Full-Width Distance (m)", Float) = 4
        _OutlineMinScale ("Outline Min Scale (far away)", Range(0, 1)) = 0.5
        _OutlineZOffset ("Outline Depth Push (m)", Range(0, 0.05)) = 0.003
        [Toggle] _OutlineNormalsUV3 ("Outline Uses Smoothed Normals In UV3", Float) = 0

        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2

        [Header(Fade)]
        _Fade ("Fade (screen-door dither, 1 = solid)", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" "UniversalMaterialType" = "Unlit" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        TEXTURE2D(_EmissionMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _ShadeColor;
            half _ShadeThreshold;
            half _ShadeSoftness;
            half _ShadowReceive;
            float _ShadowLightOffset;
            half _AmbientStrength;
            half _LightColorInfluence;
            half4 _RimColor;
            half _RimStrength;
            half _RimThreshold;
            half _RimSoftness;
            half4 _EmissionColor;
            half4 _OutlineColor;
            half _OutlineBaseTint;
            float _OutlineWidth;
            float _OutlineRefDistance;
            float _OutlineMinScale;
            float _OutlineZOffset;
            float _OutlineNormalsUV3;
            half _Cull;
            half _Fade;
        CBUFFER_END

            // see-through: scenery between the camera and a party member is dithered away in a soft window around that
            // member, so walls, gates and arches never hide the party (SeeThrough.cs sets these globals each frame).
            // _WD_SeeThrough[i] = (feet position xyz, window radius in metres at the member's depth; 0 = unused).
            // Renderers with rendering layer 8 set (characters, enemies, their weapons) are never cut.
            #define WD_SEE_THROUGH_MAX 4
            #define WD_NO_SEE_THROUGH_LAYER (1u << 8)
            float4 _WD_SeeThrough[WD_SEE_THROUGH_MAX];
            float _WD_SeeThroughCount;    // members in the array (0 = off)
            float _WD_SeeThroughMin;      // what is left at the window's centre (0 = cut clean, 1 = no effect)
            float _WD_SeeThroughLift;     // window centre above the feet (m)
            float _WD_SeeThroughMargin;   // only cut what is at least this much nearer the camera than the member (m)

            half WD_SeeThroughKeep(float3 positionWS)
            {
                if (_WD_SeeThroughCount < 0.5) return 1.0h;
                if ((asuint(unity_RenderingLayer.x) & WD_NO_SEE_THROUGH_LAYER) != 0u) return 1.0h;
                bool ortho = unity_OrthoParams.w > 0.5;
                float3 fv = TransformWorldToView(positionWS);
                half keep = 1.0h;
                [unroll] for (int k = 0; k < WD_SEE_THROUGH_MAX; k++)
                {
                    float4 m = _WD_SeeThrough[k];
                    if (k >= (int)_WD_SeeThroughCount || m.w <= 0.0) continue;
                    // ground-level things at the member's feet (rugs, low rocks) stay
                    if (positionWS.y < m.y + 0.25) continue;
                    float3 mv = TransformWorldToView(m.xyz + float3(0.0, _WD_SeeThroughLift, 0.0));
                    // view space looks down -z: nearer the camera = larger z
                    if (fv.z < mv.z + _WD_SeeThroughMargin) continue;
                    // where this fragment's line of sight crosses the member's depth plane
                    float2 onPlane = ortho ? fv.xy : fv.xy * (mv.z / min(fv.z, -0.01));
                    float2 d = onPlane - mv.xy;
                    d.y *= 0.8;   // a little taller than wide, like a standing figure
                    float r = length(d) / m.w;
                    keep = min(keep, lerp((half)_WD_SeeThroughMin, 1.0h, (half)smoothstep(0.55, 1.0, r)));
                }
                return keep;
            }

            // screen-door fade: drop a growing share of pixels on a 4x4 ordered-dither grid as _Fade (times the
            // see-through window) goes from 1 to 0, so a building can be faded (e.g. RoofFade, when it hides the hero)
            // while staying an opaque material
            void WD_FadeClip(float4 positionCS, float3 positionWS)
            {
                half f = _Fade * WD_SeeThroughKeep(positionWS);
                if (f >= 0.999) return;
                const float bayer[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
                uint2 px = (uint2)positionCS.xy & 3u;
                clip(f - (bayer[px.y * 4 + px.x] + 0.5) / 16.0);
            }

            // project-wide outline look (set globally from script if wanted): width scale (0 = unset, treated as 1) and how far the line
            // lightens toward the surface colour (0 = the per-material ink colour)
            float _WD_OutlineScale;
            float _WD_OutlineLighten;

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS   : NORMAL;
            float2 uv         : TEXCOORD0;
            float3 smoothNormalOS : TEXCOORD3; // optional smoothed normals for the outline hull
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        ENDHLSL

        // ------------------------------------------------------------------ lit cel pass
        Pass
        {
            Name "ToonForward"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                half   fogFactor  : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half3 ToonAdditional(Light l, float3 n, half3 base)
            {
                half ndl = dot(n, l.direction) * 0.5h + 0.5h;
                half band = smoothstep(_ShadeThreshold - _ShadeSoftness, _ShadeThreshold + _ShadeSoftness, ndl);
                return base * l.color * (band * l.distanceAttenuation * l.shadowAttenuation);
            }

            half4 Frag(Varyings i, half facing : VFACE) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                WD_FadeClip(i.positionCS, i.positionWS);
                half4 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor;
                float3 n = normalize(i.normalWS) * (facing >= 0 ? 1.0 : -1.0);
                float3 posWS = i.positionWS;

                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 shadowCoord = ComputeScreenPos(TransformWorldToHClip(posWS));
                #else
                    // look the shadow up a little toward the light, so a bumpy model (loose roof tiles, stonework) doesn't
                    // shadow itself in patches; occluders further than the offset (chimneys, other models) still cast
                    float4 shadowCoord = TransformWorldToShadowCoord(posWS + _MainLightPosition.xyz * _ShadowLightOffset);
                #endif
                Light mainLight = GetMainLight(shadowCoord);

                // two-tone ramp on half-lambert, then cut by cast shadows with a crisp edge
                float3 lightDir = mainLight.direction;
                half ndl = dot(n, lightDir) * 0.5h + 0.5h;
                half lit = smoothstep(_ShadeThreshold - _ShadeSoftness, _ShadeThreshold + _ShadeSoftness, ndl);
                half sh = lerp(1.0h, mainLight.shadowAttenuation, _ShadowReceive);
                lit *= smoothstep(0.4h, 0.6h, sh);

                half lum = max(max(mainLight.color.r, mainLight.color.g), mainLight.color.b);
                half3 lightCol = lerp(half3(lum, lum, lum), mainLight.color, _LightColorInfluence);
                half3 shade = base.rgb * _ShadeColor.rgb;
                half3 col = lerp(shade, base.rgb, lit) * lightCol;
                col += base.rgb * SampleSH(n) * _AmbientStrength;

                #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData = (InputData)0;
                    inputData.positionWS = posWS;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                    uint pixelLightCount = GetAdditionalLightsCount();
                    #if USE_CLUSTER_LIGHT_LOOP
                    [loop] for (uint dirIndex = 0; dirIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); dirIndex++)
                    {
                        Light dl = GetAdditionalLight(dirIndex, posWS, half4(1, 1, 1, 1));
                        col += ToonAdditional(dl, n, base.rgb);
                    }
                    #endif
                    LIGHT_LOOP_BEGIN(pixelLightCount)
                        Light al = GetAdditionalLight(lightIndex, posWS, half4(1, 1, 1, 1));
                        col += ToonAdditional(al, n, base.rgb);
                    LIGHT_LOOP_END
                #endif

                // rim: a thin bright band at grazing angles, stronger on the lit side
                float3 v = GetWorldSpaceNormalizeViewDir(posWS);
                half rim = 1.0h - saturate(dot(n, v));
                rim = smoothstep(_RimThreshold - _RimSoftness, _RimThreshold + _RimSoftness, rim) * (0.35h + 0.65h * lit);
                col += _RimColor.rgb * (rim * _RimStrength) * lightCol;

                col += _EmissionColor.rgb * SAMPLE_TEXTURE2D(_EmissionMap, sampler_BaseMap, i.uv).r;
                col = MixFog(col, i.fogFactor);
                return half4(col, 1.0h);
            }
            ENDHLSL
        }

        // ------------------------------------------------------------------ inverted-hull outline
        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex VertOutline
            #pragma fragment FragOutline
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            struct VaryingsO
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                half   fogFactor  : TEXCOORD1;
                float3 positionWS : TEXCOORD2;   // the surface under the hull (for the see-through window)
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            VaryingsO VertOutline(Attributes input)
            {
                VaryingsO o = (VaryingsO)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 nOS = _OutlineNormalsUV3 > 0.5 ? input.smoothNormalOS : input.normalOS;
                float3 nWS = normalize(TransformObjectToWorldNormal(nOS));
                float3 posVS = TransformWorldToView(posWS);
                bool ortho = unity_OrthoParams.w > 0.5;
                float dist = ortho ? _OutlineRefDistance : max(0.01, -posVS.z);
                posVS.z -= _OutlineZOffset;                       // push the hull back so it never covers the front surface
                float4 posCS = TransformWViewToHClip(posVS);

                // extrude along the screen-space normal by a constant pixel width
                float2 nCS = mul((float3x3)UNITY_MATRIX_VP, nWS).xy;
                float2 dirPx = nCS * _ScreenParams.xy;
                float len2 = dot(dirPx, dirPx);
                dirPx = len2 > 1e-10 ? dirPx * rsqrt(len2) : float2(0, 0);
                float scale = clamp(_OutlineRefDistance / dist, _OutlineMinScale, 1.0);
                float px = _OutlineWidth * (_WD_OutlineScale > 0.0 ? _WD_OutlineScale : 1.0) * scale * (_ScreenParams.y / 1080.0);
                posCS.xy += dirPx * (px * 2.0) / _ScreenParams.xy * posCS.w;

                o.positionCS = posCS;
                o.positionWS = posWS;
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                o.fogFactor = ComputeFogFactor(posCS.z);
                return o;
            }

            half4 FragOutline(VaryingsO i) : SV_Target
            {
                clip(_OutlineWidth - 0.001);
                WD_FadeClip(i.positionCS, i.positionWS);
                half3 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
                half3 c = lerp(_OutlineColor.rgb, base * 0.35h, _OutlineBaseTint);
                c = lerp(c, base * 0.62h, saturate(_WD_OutlineLighten));
                c = MixFog(c, i.fogFactor);
                return half4(c, 1.0h);
            }
            ENDHLSL
        }

        // ------------------------------------------------------------------ shadow caster
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex VertShadow
            #pragma fragment FragShadow
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct VaryingsS { float4 positionCS : SV_POSITION; };

            VaryingsS VertShadow(Attributes input)
            {
                VaryingsS o;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 nWS = TransformObjectToWorldNormal(input.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDir = normalize(_LightPosition - posWS);
                #else
                    float3 lightDir = _LightDirection;
                #endif
                float4 posCS = TransformWorldToHClip(ApplyShadowBias(posWS, nWS, lightDir));
                o.positionCS = ApplyShadowClamping(posCS);
                return o;
            }

            half4 FragShadow(VaryingsS i) : SV_Target { return 0; }
            ENDHLSL
        }

        // ------------------------------------------------------------------ depth prepass
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex VertDepth
            #pragma fragment FragDepth
            #pragma multi_compile_instancing

            struct VaryingsD { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };

            VaryingsD VertDepth(Attributes input)
            {
                VaryingsD o;
                UNITY_SETUP_INSTANCE_ID(input);
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }

            half FragDepth(VaryingsD i) : SV_Target { WD_FadeClip(i.positionCS, i.positionWS); return i.positionCS.z; }
            ENDHLSL
        }

        // ------------------------------------------------------------------ depth + normals (SSAO, edge effects)
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex VertDN
            #pragma fragment FragDN
            #pragma multi_compile_instancing

            struct VaryingsDN { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 positionWS : TEXCOORD1; };

            VaryingsDN VertDN(Attributes input)
            {
                VaryingsDN o;
                UNITY_SETUP_INSTANCE_ID(input);
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }

            half4 FragDN(VaryingsDN i) : SV_Target
            {
                WD_FadeClip(i.positionCS, i.positionWS);
                return half4(NormalizeNormalPerPixel(i.normalWS), 0.0h);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
