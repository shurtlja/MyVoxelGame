// MonoGame-compatible effect for tiled atlas sampling
// Based on BasicEffect pattern

float4x4 WorldViewProj : register(c0);
float2 TileSize : register(c4);
float3 AmbientColor : register(c5);
float3 LightDir : register(c6);
float3 LightColor : register(c7);

texture Atlas : register(t0);
sampler AtlasSampler : register(s0)
{
    Texture = <Atlas>;
    AddressU = Clamp;
    AddressV = Clamp;
    MagFilter = Point;
    MinFilter = Point;
    MipFilter = Point;
};

struct VS_INPUT
{
    float3 Position : POSITION0;
    float3 Normal : NORMAL0;
    float2 LocalUV : TEXCOORD0;
    float2 AtlasOffset : TEXCOORD1;
};

struct VS_OUTPUT
{
    float4 Position : SV_POSITION;
    float3 Normal : TEXCOORD2;
    float2 LocalUV : TEXCOORD0;
    float2 AtlasOffset : TEXCOORD1;
};

VS_OUTPUT MainVS(VS_INPUT input)
{
    VS_OUTPUT output;
    output.Position = mul(float4(input.Position, 1), WorldViewProj);
    output.Normal = input.Normal;
    output.LocalUV = input.LocalUV;
    output.AtlasOffset = input.AtlasOffset;
    return output;
}

float4 MainPS(VS_OUTPUT input) : SV_TARGET
{
    // Tile the local UV
    float2 tiledUV = frac(input.LocalUV);
    float2 sampleUV = input.AtlasOffset + tiledUV * TileSize;
    
    // Sample atlas
    float4 texColor = tex2D(AtlasSampler, sampleUV);
    
    // Simple lighting
    float3 normal = normalize(input.Normal);
    float ndotl = saturate(dot(normal, -LightDir));
    float3 lit = AmbientColor + LightColor * ndotl;
    
    return float4(texColor.rgb * lit, texColor.a);
}

technique Main
{
    pass P0
    {
        VertexShader = compile vs_2_0 MainVS();
        PixelShader = compile ps_2_0 MainPS();
    }
}
