// The puppeteer's hand sprite with living fingers: each finger (knuckle -> tip segment in sprite UV)
// is warped sideways (sway) and along its length (press/tap). The warp fades to zero at the knuckle
// and at the tip, so the fingertips stay planted on the bar and the bar itself never moves.
// Driven by PuppeteerHand (_Fingers, _Press, _Sway); otherwise a plain unlit, vertex-tinted sprite.
Shader "Puppet/PuppeteerHandFingers"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Width ("Finger half width (uv)", Float) = 0.035
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            float4 _UVRect;      // sprite rect in the texture (xy offset, zw size)
            float4 _Fingers[4];  // knuckle.xy, tip.xy (sprite-normalised uv, v up)
            float4 _Press;       // per finger: shift along the finger (uv)
            float4 _Sway;        // per finger: shift across the finger (uv)
            float _Width;

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = TransformObjectToHClip(v.vertex.xyz);
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                float4 rect = _UVRect.z > 0 ? _UVRect : float4(0, 0, 1, 1);
                float2 uv = (i.uv - rect.xy) / rect.zw;
                float2 d = 0;
                [unroll] for (int k = 0; k < 4; k++)
                {
                    float2 K = _Fingers[k].xy, ax = _Fingers[k].zw - K;
                    float len2 = max(dot(ax, ax), 1e-6);
                    float t = saturate(dot(uv - K, ax) / len2);
                    float dist = length(uv - (K + ax * t));
                    float w = exp(-dist * dist / (_Width * _Width)) * sin(PI * t);
                    float2 dir = ax * rsqrt(len2), perp = float2(-dir.y, dir.x);
                    // Sample nearer the knuckle -> the finger's drawing slides toward the tip (a press).
                    d += w * (-dir * _Press[k] + perp * _Sway[k]);
                }
                half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, (uv + d) * rect.zw + rect.xy);
                return c * i.color;
            }
            ENDHLSL
        }
    }
}
