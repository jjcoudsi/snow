// SNOW_TriplanarLit (art bible C 9.3): URP Lit-style PBR for meshes with no usable UVs (the v1 Blender buildings).
// Textures are projected along world X, Y and Z and blended by the surface normal, so they tile at a fixed real-world
// size (_TileSize metres per repeat) on any shape and scale. Hand-written HLSL because Shader Graph is not available
// headless; same lighting as URP Lit (UniversalFragmentPBR), metallic workflow.
//   _BaseMap  albedo (sRGB) x _BaseColor tint
//   _BumpMap  OpenGL (+Y) normal map (ambientCG NormalGL / Poly Haven nor_gl), _NORMALMAP keyword
//   _MaskMap  URP mask-map packing (art bible 3.2): R metallic, G occlusion, B detail mask (unused), A smoothness.
//             _MASKMAP keyword. Without it, _Metallic and _Smoothness are used as plain values.
// Cost: 3 samples per map (9 with all maps), no tangents or UVs needed. SRP Batcher compatible (all material
// properties in UnityPerMaterial, identical in every pass). World-space: only for things that never move.
// Passes: ForwardLit, ShadowCaster, DepthOnly, DepthNormals (vertex normal; enough for SSAO). No Meta pass (no baking),
// no DOTS instancing (GPU Resident Drawer is off in SnowURP), so half the variants of URP Lit.
// _ObjectSpace (keyword _OBJECTSPACE): projects in object space (positionOS x object scale, so tileM stays in metres)
// so the texture travels with moving parts (doors). Same shader/CBUFFER, so SRP Batcher still works.
// Lives in Resources so player builds include it (same as SnowSignText). Materials: Editor/TownMaterialBaker.cs.
Shader "SNOW/Triplanar Lit"
{
  Properties
  {
    _BaseMap ("Albedo (sRGB)", 2D) = "white" {}
    _BaseColor ("Tint", Color) = (1, 1, 1, 1)
    [Normal] _BumpMap ("Normal (OpenGL)", 2D) = "bump" {}
    _BumpScale ("Normal Strength", Range(0, 2)) = 1
    _MaskMap ("Mask (R metal, G AO, B detail, A smooth)", 2D) = "white" {}
    [Gamma] _Metallic ("Metallic (scale with mask)", Range(0, 1)) = 0
    _Smoothness ("Smoothness (scale with mask)", Range(0, 1)) = 0.3
    _OcclusionStrength ("Occlusion Strength", Range(0, 1)) = 1
    _TileSize ("Tile Size (metres per repeat)", Float) = 2.5
    _BlendSharpness ("Blend Sharpness", Range(1, 16)) = 4
    [ToggleUI] _ReceiveShadows ("Receive Shadows", Float) = 1
    [Toggle(_OBJECTSPACE)] _ObjectSpace ("Object-space projection (moving parts)", Float) = 0
  }

  SubShader
  {
    Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" "UniversalMaterialType" = "Lit" "IgnoreProjector" = "True" }
    LOD 300

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

    CBUFFER_START(UnityPerMaterial)
      half4 _BaseColor;
      half _BumpScale;
      half _Metallic;
      half _Smoothness;
      half _OcclusionStrength;
      float _TileSize;
      half _BlendSharpness;
      half _ReceiveShadows;
      half _ObjectSpace;
    CBUFFER_END

    TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
    TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
    TEXTURE2D(_MaskMap); SAMPLER(sampler_MaskMap);

    // Projection UVs + blend weights for one pixel. The X and Z projections flip u on the back faces so text-like
    // detail (brick courses, siding) is not mirrored; the normal-map x is flipped to match.
    struct Tri
    {
      float2 uvX, uvY, uvZ;
      half3 w;
      half3 axisSign;
    };

    Tri MakeTri(float3 positionWS, half3 normalWS)
    {
      Tri t;
      float3 p = positionWS / max(_TileSize, 0.01);
      t.axisSign = half3(normalWS.x < 0 ? -1 : 1, normalWS.y < 0 ? -1 : 1, normalWS.z < 0 ? -1 : 1);
      t.uvX = float2(p.z * t.axisSign.x, p.y);
      t.uvY = float2(p.x * t.axisSign.y, p.z);
      t.uvZ = float2(-p.x * t.axisSign.z, p.y);
      half3 w = pow(abs(normalWS), _BlendSharpness);
      t.w = w / max(w.x + w.y + w.z, 1e-4h);
      return t;
    }
    ENDHLSL

    // ------------------------------------------------------------------------------------------------ ForwardLit
    Pass
    {
      Name "ForwardLit"
      Tags { "LightMode" = "UniversalForward" }
      Cull Back
      ZWrite On
      ZTest LEqual

      HLSLPROGRAM
      #pragma target 3.0
      #pragma vertex vert
      #pragma fragment frag

      #pragma shader_feature_local_fragment _NORMALMAP
      #pragma shader_feature_local_fragment _MASKMAP
      #pragma shader_feature_local _OBJECTSPACE

      // URP keywords (the subset the SNOW pipeline uses: forward, no lightmaps, no APV, no light layers)
      #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
      #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
      #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
      #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
      #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
      #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
      #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
      #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
      #pragma multi_compile_fog
      #pragma multi_compile_instancing

      #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

      struct Attributes
      {
        float4 positionOS : POSITION;
        float3 normalOS : NORMAL;
        UNITY_VERTEX_INPUT_INSTANCE_ID
      };

      struct Varyings
      {
        float4 positionCS : SV_POSITION;
        float3 positionWS : TEXCOORD0;
        half3 normalWS : TEXCOORD1;
        half4 fogFactorAndVertexLight : TEXCOORD2; // x fog, yzw vertex lights
        #if defined(_OBJECTSPACE)
        float3 projPos : TEXCOORD3;  // positionOS x object scale (metres)
        half3 normalOS : TEXCOORD4;
        #endif
        UNITY_VERTEX_INPUT_INSTANCE_ID
        UNITY_VERTEX_OUTPUT_STEREO
      };

      Varyings vert(Attributes input)
      {
        Varyings o = (Varyings)0;
        UNITY_SETUP_INSTANCE_ID(input);
        UNITY_TRANSFER_INSTANCE_ID(input, o);
        UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
        VertexPositionInputs vp = GetVertexPositionInputs(input.positionOS.xyz);
        o.positionCS = vp.positionCS;
        o.positionWS = vp.positionWS;
        o.normalWS = (half3)TransformObjectToWorldNormal(input.normalOS);
        #if defined(_OBJECTSPACE)
          // object scale = length of the object-to-world basis columns
          float3 oscale = float3(length(float3(unity_ObjectToWorld._m00, unity_ObjectToWorld._m10, unity_ObjectToWorld._m20)),
                                 length(float3(unity_ObjectToWorld._m01, unity_ObjectToWorld._m11, unity_ObjectToWorld._m21)),
                                 length(float3(unity_ObjectToWorld._m02, unity_ObjectToWorld._m12, unity_ObjectToWorld._m22)));
          o.projPos = input.positionOS.xyz * oscale;
          o.normalOS = (half3)input.normalOS;
        #endif
        half3 vertexLight = VertexLighting(vp.positionWS, o.normalWS);
        o.fogFactorAndVertexLight = half4(ComputeFogFactor(vp.positionCS.z), vertexLight);
        return o;
      }

      half4 frag(Varyings input) : SV_Target
      {
        UNITY_SETUP_INSTANCE_ID(input);
        UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

        half3 n = normalize(input.normalWS);
        #if defined(_OBJECTSPACE)
          // project and blend in object space; n is the object-space normal during projection, converted back after
          half3 nWorld = n;
          n = normalize(input.normalOS);
          Tri t = MakeTri(input.projPos, n);
        #else
          Tri t = MakeTri(input.positionWS, n);
        #endif

        half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, t.uvX).rgb * t.w.x
                     + SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, t.uvY).rgb * t.w.y
                     + SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, t.uvZ).rgb * t.w.z;

        half metallic = _Metallic, smoothness = _Smoothness, occlusion = 1;
        #if defined(_MASKMAP)
          half4 mask = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, t.uvX) * t.w.x
                     + SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, t.uvY) * t.w.y
                     + SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, t.uvZ) * t.w.z;
          metallic *= mask.r;
          smoothness *= mask.a;
          occlusion = lerp(1, mask.g, _OcclusionStrength);
        #endif

        half3 normalWS = n;
        #if defined(_NORMALMAP)
          // Whiteout blend per projection (Golus, "Normal Mapping for a Triplanar Shader"), u flips undone on x.
          half3 tX = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, t.uvX), _BumpScale);
          half3 tY = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, t.uvY), _BumpScale);
          half3 tZ = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, t.uvZ), _BumpScale);
          tX.x *= t.axisSign.x; tY.x *= t.axisSign.y; tZ.x *= -t.axisSign.z;
          half3 an = abs(n);
          tX = half3(tX.xy + n.zy, an.x * tX.z * t.axisSign.x);
          tY = half3(tY.xy + n.xz, an.y * tY.z * t.axisSign.y);
          tZ = half3(tZ.xy + n.xy, an.z * tZ.z * t.axisSign.z);
          normalWS = normalize(tX.zyx * t.w.x + tY.xzy * t.w.y + tZ.xyz * t.w.z);
        #endif

        #if defined(_OBJECTSPACE)
          #if defined(_NORMALMAP)
            normalWS = normalize(TransformObjectToWorldNormal(normalWS));
          #else
            normalWS = nWorld;
          #endif
        #endif

        InputData inputData = (InputData)0;
        inputData.positionWS = input.positionWS;
        inputData.positionCS = input.positionCS;
        inputData.normalWS = normalWS;
        inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
        #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
          inputData.shadowCoord = _ReceiveShadows > 0.5 ? TransformWorldToShadowCoord(input.positionWS) : float4(0, 0, 0, 0);
        #endif
        inputData.fogCoord = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactorAndVertexLight.x);
        inputData.vertexLighting = input.fogFactorAndVertexLight.yzw;
        inputData.bakedGI = SampleSHPixel(half3(0, 0, 0), normalWS);
        inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
        inputData.shadowMask = half4(1, 1, 1, 1);

        SurfaceData s = (SurfaceData)0;
        s.albedo = albedo * _BaseColor.rgb;
        s.metallic = metallic;
        s.specular = half3(0, 0, 0);
        s.smoothness = smoothness;
        s.occlusion = occlusion;
        s.normalTS = half3(0, 0, 1);
        s.alpha = 1;

        half4 color = UniversalFragmentPBR(inputData, s);
        color.rgb = MixFog(color.rgb, inputData.fogCoord);
        color.a = 1;
        return color;
      }
      ENDHLSL
    }

    // ------------------------------------------------------------------------------------------------ ShadowCaster
    Pass
    {
      Name "ShadowCaster"
      Tags { "LightMode" = "ShadowCaster" }
      ZWrite On
      ZTest LEqual
      ColorMask 0
      Cull Back

      HLSLPROGRAM
      #pragma target 3.0
      #pragma vertex ShadowPassVertex
      #pragma fragment ShadowPassFragment
      #pragma multi_compile_instancing
      #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
      // URP's own caster: needs nothing from the material unless _ALPHATEST_ON, which this shader never sets.
      #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
      ENDHLSL
    }

    // ------------------------------------------------------------------------------------------------ DepthOnly
    Pass
    {
      Name "DepthOnly"
      Tags { "LightMode" = "DepthOnly" }
      ZWrite On
      ColorMask R
      Cull Back

      HLSLPROGRAM
      #pragma target 3.0
      #pragma vertex DepthOnlyVertex
      #pragma fragment DepthOnlyFragment
      #pragma multi_compile_instancing
      #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
      ENDHLSL
    }

    // ------------------------------------------------------------------------------------------------ DepthNormals
    Pass
    {
      Name "DepthNormals"
      Tags { "LightMode" = "DepthNormals" }
      ZWrite On
      Cull Back

      HLSLPROGRAM
      #pragma target 3.0
      #pragma vertex vertDN
      #pragma fragment fragDN
      #pragma multi_compile_instancing

      struct AttributesDN { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
      struct VaryingsDN { float4 positionCS : SV_POSITION; half3 normalWS : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID UNITY_VERTEX_OUTPUT_STEREO };

      VaryingsDN vertDN(AttributesDN input)
      {
        VaryingsDN o = (VaryingsDN)0;
        UNITY_SETUP_INSTANCE_ID(input);
        UNITY_TRANSFER_INSTANCE_ID(input, o);
        UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
        o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
        o.normalWS = (half3)TransformObjectToWorldNormal(input.normalOS);
        return o;
      }

      half4 fragDN(VaryingsDN input) : SV_Target
      {
        UNITY_SETUP_INSTANCE_ID(input);
        UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
        return half4(NormalizeNormalPerPixel(input.normalWS), 0.0);
      }
      ENDHLSL
    }
  }

  FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
