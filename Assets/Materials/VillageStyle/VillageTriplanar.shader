// Village-style surface for Claude-made props (boxes, cylinders, spheres with no real UVs).
// Projects a tileable texture cut from the LowPolyVillageAll pack along the object's own axes,
// in metres (object scale included), so a plank, a post or an awning strip never stretches it.
// With "Grain follows long side" on, the texture's vertical grain runs along each face's longer side.
// Textures are grey detail swatches (mean 0.5 per channel): colour = Tint x 2 x detail, Contrast scales the brush strokes.
Shader "CastleOfDice/Village Triplanar"
{
    Properties
    {
        _BaseMap("Texture (tileable)", 2D) = "white" {}
        _BaseColor("Colour", Color) = (1, 1, 1, 1)
        _Contrast("Detail contrast", Range(0, 2)) = 1
        _ColorMap("Colour map on mesh UV (palette models)", 2D) = "white" {}
        [HDR] _EmissionColor("Emission", Color) = (0, 0, 0, 1)
        _TileSize("Metres per texture repeat", Float) = 1
        [Toggle] _GrainFollowsLength("Grain follows long side", Float) = 1
        _BlendSharpness("Face blend sharpness", Range(1, 32)) = 12
        _RandomOffset("Random offset per object", Range(0, 1)) = 1
        _Smoothness("Smoothness", Range(0, 1)) = 0.08

        [Header(Glow and glass)]
        _TopColor("Top tint (bottom to top gradient)", Color) = (1, 1, 1, 1)
        [Toggle] _GradientFromUV("Gradient from mesh UV v (else object height)", Float) = 0
        _Glow("Glow (colour lights itself)", Float) = 0
        [HDR] _RimColor("Rim light", Color) = (0, 0, 0, 1)
        _RimPower("Rim power", Range(0.5, 8)) = 3
        _Shine("Painted shine spot", Float) = 0
        _ShineSize("Shine spot size", Range(0.7, 0.995)) = 0.92
        _ScrollSpeed("Scroll (metres per second, xy)", Vector) = (0, 0, 0, 0)

        [HideInInspector] _Cutoff("Alpha cutoff", Float) = 0.5
        [HideInInspector] _Surface("Surface", Float) = 0
        [HideInInspector] _Cull("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        LOD 300

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _EmissionColor;
            half _Contrast;
            half _Cutoff;
            half _Surface;
            float _TileSize;
            float _GrainFollowsLength;
            float _BlendSharpness;
            float _RandomOffset;
            half _Smoothness;
            half4 _TopColor;
            half _GradientFromUV;
            half4 _RimColor;
            half _Glow;
            half _RimPower;
            half _Shine;
            half _ShineSize;
            float4 _ScrollSpeed;
        CBUFFER_END

        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceInput.hlsl"
        TEXTURE2D(_ColorMap); SAMPLER(sampler_ColorMap);
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull[_Cull]

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float2 staticLightmapUV : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float3 positionOSm : TEXCOORD2; // object space in metres
                float3 normalOS : TEXCOORD3;
                float4 scaleAndSeed : TEXCOORD4;
                half fogFactor : TEXCOORD5;
                DECLARE_LIGHTMAP_OR_SH(staticLightmapUV, vertexSH, 6);
            #ifdef USE_APV_PROBE_OCCLUSION
                float4 probeOcclusion : TEXCOORD7;
            #endif
                float2 uv : TEXCOORD8;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                VertexPositionInputs vp = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = vp.positionCS;
                o.positionWS = vp.positionWS;
                o.normalWS = NormalizeNormalPerVertex(TransformObjectToWorldNormal(input.normalOS));

                float4x4 m = GetObjectToWorldMatrix();
                float3 scale = float3(length(m._m00_m10_m20), length(m._m01_m11_m21), length(m._m02_m12_m22));
                float3 origin = m._m03_m13_m23;
                float seed = frac(sin(dot(origin, float3(12.9898, 78.233, 37.719))) * 43758.5453);
                o.positionOSm = input.positionOS.xyz * scale;
                o.normalOS = input.normalOS;
                o.uv = input.uv;
                o.scaleAndSeed = float4(scale, seed);

                o.fogFactor = ComputeFogFactor(vp.positionCS.z);
                OUTPUT_LIGHTMAP_UV(input.staticLightmapUV, unity_LightmapST, o.staticLightmapUV);
                OUTPUT_SH4(vp.positionWS, o.normalWS.xyz, GetWorldSpaceNormalizeViewDir(vp.positionWS), o.vertexSH, o.probeOcclusion);
                return o;
            }

            half3 SampleTriplanar(float3 p, float3 n, float3 s, float seed)
            {
                float3 w = pow(abs(n), _BlendSharpness);
                w /= max(w.x + w.y + w.z, 1e-4);
                p /= max(_TileSize, 1e-3);
                bool grain = _GrainFollowsLength > 0.5;
                // texture grain runs along V; put V on the longer side of each face
                float2 uvX = (grain && s.z > s.y) ? p.yz : p.zy;
                float2 uvY = (grain && s.x > s.z) ? p.zx : p.xz;
                float2 uvZ = (grain && s.x > s.y) ? p.yx : p.xy;
                float2 off = float2(seed, frac(seed * 7.31)) * _RandomOffset + _Time.y * _ScrollSpeed.xy / max(_TileSize, 1e-3);
                half3 c = 0;
                c += SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvX + off).rgb * w.x;
                c += SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvY + off.yx).rgb * w.y;
                c += SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvZ + off * 1.7).rgb * w.z;
                return c;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float3 nOS = normalize(input.normalOS);
                half3 detail = SampleTriplanar(input.positionOSm, nOS, input.scaleAndSeed.xyz, input.scaleAndSeed.w);
                half3 palette = SAMPLE_TEXTURE2D(_ColorMap, sampler_ColorMap, input.uv).rgb;
                half3 albedo = saturate(_BaseColor.rgb * palette * 2 * lerp(0.5, detail, _Contrast));
                // flames and lanterns: tint towards _TopColor from the mesh's bottom to its top
                float3 posOS = input.positionOSm / max(input.scaleAndSeed.xyz, 1e-4);
                // meshes without UVs (combined builder meshes) fall back to object height
                half grad = (_GradientFromUV > 0.5 && input.uv.y > 0.001) ? saturate(input.uv.y) : saturate(posOS.y + 0.5);
                albedo *= lerp(half3(1, 1, 1), _TopColor.rgb, grad);

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalWS = NormalizeNormalPerPixel(input.normalWS);
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
            #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
            #endif
                inputData.fogCoord = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactor);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
            #if !defined(LIGHTMAP_ON) && (defined(PROBE_VOLUMES_L1) || defined(PROBE_VOLUMES_L2))
                inputData.bakedGI = SAMPLE_GI(input.vertexSH, GetAbsolutePositionWS(inputData.positionWS), inputData.normalWS,
                    inputData.viewDirectionWS, input.positionCS.xy, input.probeOcclusion, inputData.shadowMask);
            #else
                inputData.bakedGI = SAMPLE_GI(input.staticLightmapUV, input.vertexSH, inputData.normalWS);
                inputData.shadowMask = SAMPLE_SHADOWMASK(input.staticLightmapUV);
            #endif

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo;
                surface.metallic = 0;
                surface.specular = 0;
                surface.smoothness = _Smoothness;
                surface.normalTS = half3(0, 0, 1);
                surface.occlusion = 1;
                surface.alpha = 1;
                surface.emission = _EmissionColor.rgb + albedo * _Glow;
                // glass, gems and water: soft rim light and a hand-painted white shine spot (fixed upper left, in view space)
                half ndv = saturate(dot(inputData.normalWS, inputData.viewDirectionWS));
                surface.emission += _RimColor.rgb * pow(1 - ndv, _RimPower);
                half3 nView = TransformWorldToViewDir(inputData.normalWS, true);
                half spot = dot(nView, half3(-0.42, 0.55, 0.72));
                surface.emission += _Shine * smoothstep(_ShineSize, _ShineSize + (1 - _ShineSize) * 0.35, spot);

                half4 color = UniversalFragmentPBR(inputData, surface);
                color.rgb = MixFog(color.rgb, inputData.fogCoord);
                color.a = 1;
                return color;
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull[_Cull]

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull[_Cull]

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull[_Cull]

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthNormalsPass.hlsl"
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
