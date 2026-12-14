Shader "Hidden/DigiPhant/WaterShopColour"
{
    Properties { _MainTex ("Shop artwork", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 frag(v2f_img input) : SV_Target
            {
                float4 colour = tex2D(_MainTex, input.uv);
                return float4(GammaToLinearSpace(colour.rgb), colour.a);
            }
            ENDCG
        }
    }
}
