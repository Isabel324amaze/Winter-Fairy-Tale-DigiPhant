Shader "DigiPhant/BattleArtwork" {
Properties { _MainTex("Artwork",2D)="white" {} }
SubShader {
 Tags { "Queue"="Transparent-100" "RenderType"="Transparent" }
 Pass {
 Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
 CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "UnityCG.cginc"
 sampler2D _MainTex;
 struct V { float4 position:SV_POSITION; float2 uv:TEXCOORD0; };
 V vert(appdata_base v){V o;o.position=UnityObjectToClipPos(v.vertex);o.uv=v.texcoord.xy;return o;}
 fixed4 frag(V i):SV_Target{return tex2D(_MainTex,i.uv);}
 ENDCG
 }
}
}
