// Shader très simple pour tous les visuels 2D du jeu (fond, bulles, cartes, panneaux) :
// texture x teinte, transparent, sans lumière. _Grey désature (place d'un joueur non inscrit). Placé dans Resources pour être inclus dans le build.
Shader "TempOctopus/Unlit Tint"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Grey ("Grey (place non inscrite)", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            fixed _Grey;   // 1 = gris et estompé (réglé par MaterialPropertyBlock sur une place non inscrite)

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv) * _Color;
                fixed l = dot(c.rgb, fixed3(0.299, 0.587, 0.114));
                c.rgb = lerp(c.rgb, l.xxx * 0.6, _Grey);
                c.a *= lerp(1.0, 0.7, _Grey);
                return c;
            }
            ENDCG
        }
    }
}
