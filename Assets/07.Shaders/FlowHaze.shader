// 몰입 단계가 오른 pane의 가장자리를 천천히 흐르는 안개로 뿌옇게 덮는 UI 셰이더
Shader "SudoMakeGame/FlowHaze"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}

        // 안개 폭과 얼룩 하나의 크기(1080p 기준 px)
        _Width ("Width", Float) = 170
        _NoiseSize ("Noise Size", Float) = 150

        // 얼룩의 진하기(0이면 고른 안개)와 흐르는 속도
        _NoiseStrength ("Noise Strength", Range(0, 1)) = 0.6
        _Speed ("Speed", Float) = 0.12
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float _Width;
            float _NoiseSize;
            float _NoiseStrength;
            float _Speed;

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }

            float hash(float2 p)
            {
                float3 q = frac(p.xyx * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            // 격자점의 무작위 값을 부드럽게 이은 얼룩
            float valueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3 - 2 * f);
                float bottom = lerp(hash(i), hash(i + float2(1, 0)), f.x);
                float top = lerp(hash(i + float2(0, 1)), hash(i + float2(1, 1)), f.x);
                return lerp(bottom, top, f.y);
            }

            float4 frag(v2f i) : SV_Target
            {
                // pane의 크기와 이 픽셀의 자리를 1080p 기준 px로 바꿈
                float2 size = 1080 / (_ScreenParams.y * max(fwidth(i.uv), 1e-6));
                float2 position = i.uv * size;

                // 작은 pane에서는 가운데까지 덮지 않게 폭을 줄임
                float width = min(_Width, min(size.x, size.y) * 0.3);

                // 가장자리에서 1, 폭만큼 들어오면 0(모서리는 둥글게)
                float2 inset = saturate(1 - min(position, size - position) / width);
                float edge = saturate(length(inset));
                edge *= edge * edge;

                // 크기와 방향이 다른 얼룩 두 겹을 흘려 안개처럼 보이게 함
                float2 p = position / _NoiseSize;
                float time = _Time.y * _Speed;
                float noise = valueNoise(p + float2(time, time * 0.6)) * 0.65
                    + valueNoise(p * 2.3 - float2(time * 1.4, time * 0.5) + 17) * 0.35;

                float4 color = i.color;
                color.a *= edge * lerp(1, noise * 1.4, _NoiseStrength);

                // 어두운 배경에서 밝기 띠가 보이지 않게 아주 약한 점을 섞음
                color.a = saturate(color.a + (hash(i.vertex.xy) - 0.5) / 512 * step(0.0001, color.a));
                return color;
            }
            ENDCG
        }
    }
}
