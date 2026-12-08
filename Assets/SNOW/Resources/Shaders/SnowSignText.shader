// World-space sign text for TextMesh. The font's own material uses the GUI text shader, which
// draws on top of everything and from both sides, so signs showed through walls and read
// mirrored from behind. This one depth-tests like normal geometry and culls the back face.
// It lives in Resources so player builds include it.
Shader "SNOW/Sign Text"
{
  Properties
  {
    _MainTex ("Font Texture", 2D) = "white" {}
    _Color ("Text Color", Color) = (1, 1, 1, 1)
  }
  SubShader
  {
    Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "RenderPipeline" = "UniversalPipeline" }
    Pass
    {
      Cull Back
      ZWrite Off
      ZTest LEqual
      Blend SrcAlpha OneMinusSrcAlpha

      HLSLPROGRAM
      #pragma vertex vert
      #pragma fragment frag
      #pragma multi_compile_fog
      #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

      TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
      CBUFFER_START(UnityPerMaterial)
        float4 _MainTex_ST;
        half4 _Color;
      CBUFFER_END

      struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
      struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; float fog : TEXCOORD1; };

      Varyings vert(Attributes i)
      {
        Varyings o;
        o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
        o.color = i.color * _Color;
        o.uv = TRANSFORM_TEX(i.uv, _MainTex);
        o.fog = ComputeFogFactor(o.positionCS.z);
        return o;
      }

      half4 frag(Varyings i) : SV_Target
      {
        half4 c = i.color;
        c.a *= SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).a;
        c.rgb = MixFog(c.rgb, i.fog);
        return c;
      }
      ENDHLSL
    }
  }
}
