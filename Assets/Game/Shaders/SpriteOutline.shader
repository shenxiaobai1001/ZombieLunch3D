Shader "Game/SpriteOutline"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _OutlineColor ("Outline Color", Color) = (1, 0.92, 0.25, 1)
        _OutlineWidth ("Outline Width", Range(0, 24)) = 8
        [MaterialToggle] PixelSnap ("Pixel snap", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ PIXELSNAP_ON
            #include "UnityCG.cginc"

            struct appdata_t
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            fixed4 _Color;
            fixed4 _OutlineColor;
            float _OutlineWidth;

            v2f vert(appdata_t IN)
            {
                v2f OUT;
                OUT.vertex = UnityObjectToClipPos(IN.vertex);
                OUT.texcoord = IN.texcoord;
                OUT.color = IN.color * _Color;
                #ifdef PIXELSNAP_ON
                OUT.vertex = UnityPixelSnap(OUT.vertex);
                #endif
                return OUT;
            }

            fixed4 Sample(float2 uv)
            {
                return tex2D(_MainTex, uv);
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                float2 uv = IN.texcoord;
                fixed4 c = Sample(uv) * IN.color;
                c.rgb *= c.a;

                // 双圈采样，粗描边更实
                float2 px = _MainTex_TexelSize.xy * _OutlineWidth;
                float2 px2 = px * 0.5;
                float a =
                    Sample(uv + float2( px.x, 0)).a +
                    Sample(uv + float2(-px.x, 0)).a +
                    Sample(uv + float2(0,  px.y)).a +
                    Sample(uv + float2(0, -px.y)).a +
                    Sample(uv + float2( px.x,  px.y)).a +
                    Sample(uv + float2(-px.x,  px.y)).a +
                    Sample(uv + float2( px.x, -px.y)).a +
                    Sample(uv + float2(-px.x, -px.y)).a +
                    Sample(uv + float2( px2.x, 0)).a +
                    Sample(uv + float2(-px2.x, 0)).a +
                    Sample(uv + float2(0,  px2.y)).a +
                    Sample(uv + float2(0, -px2.y)).a;

                float outline = saturate(a) * (1.0 - c.a);
                fixed4 o = _OutlineColor;
                o.a *= outline;
                o.rgb *= o.a;

                return o + c;
            }
            ENDCG
        }
    }
}
