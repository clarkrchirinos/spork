// Adds one more picture to an average of pictures (see SporkBuilder.Trailer.cs). Only for filming in the editor.
Shader "Hidden/Spork/FilmAverage"
{
    Properties { _MainTex ("", 2D) = "black" {} _Share ("", Float) = 1 }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float _Share;
            float4 frag(v2f_img i) : SV_Target { return float4(tex2D(_MainTex, i.uv).rgb, _Share); }
            ENDHLSL
        }
    }
}
