Shader "Prototype/Enemy Hit Decal"
{
    Properties
    {
        [PerRendererData] _MainTex ("Decal", 2D) = "white" {}
        [PerRendererData] _BodyTex ("Enemy Sprite", 2D) = "white" {}
        [PerRendererData] _BodyRect ("Enemy Sprite UV Rect", Vector) = (0, 0, 1, 1)
        [PerRendererData] _BodyMapping ("Decal to Enemy Sprite", Vector) = (1, 1, 0, 0)
        [PerRendererData] _UseBoneRegion ("Use Bone Region", Float) = 0
        [PerRendererData] _BoneRegion ("Bone Region Mask", 2D) = "black" {}
        [PerRendererData] _BoneDecal ("Bone Decal", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        [HideInInspector] _RendererColor ("Renderer Color", Color) = (1, 1, 1, 1)
        [HideInInspector] _Flip ("Flip", Vector) = (1, 1, 1, 1)
        [PerRendererData] _AlphaTex ("External Alpha", 2D) = "white" {}
        [PerRendererData] _EnableExternalAlpha ("Enable External Alpha", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
            "DisableBatching" = "True"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        // Keep the coplanar decal above the body while preserving scene occlusion.
        Offset -1, -2
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex DecalVertex
            #pragma fragment DecalFragment
            #pragma multi_compile _ ETC1_EXTERNAL_ALPHA
            #include "UnitySprites.cginc"

            sampler2D _BodyTex;
            float4 _BodyRect;
            float4 _BodyMapping;
            float _UseBoneRegion;
            sampler2D _BoneRegion;
            sampler2D _BoneDecal;

            struct DecalVaryings
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 decalUv : TEXCOORD0;
                float2 bodyUv : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            DecalVaryings DecalVertex(appdata_t input)
            {
                v2f sprite = SpriteVert(input);
                DecalVaryings output;
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.vertex = sprite.vertex;
                output.color = sprite.color;
                output.decalUv = sprite.texcoord;
                // The decal and the body flip together, so mask lookup uses unflipped vertices.
                output.bodyUv = input.vertex.xy * _BodyMapping.xy + _BodyMapping.zw;
                return output;
            }

            fixed4 DecalFragment(DecalVaryings input) : SV_Target
            {
                float2 inset = min(input.bodyUv, 1.0 - input.bodyUv);
                clip(min(inset.x, inset.y));
                float2 textureUv = _BodyRect.xy + input.bodyUv * _BodyRect.zw;
                fixed4 decal = SampleSpriteTexture(input.decalUv);
                if (_UseBoneRegion > 0.5 && tex2D(_BoneRegion, input.bodyUv).r > 0.5)
                {
                    decal = tex2D(_BoneDecal, input.decalUv);
                }

                fixed4 color = decal * input.color;
                color.a *= tex2D(_BodyTex, textureUv).a;
                color.rgb *= color.a;
                return color;
            }
            ENDCG
        }
    }
}
