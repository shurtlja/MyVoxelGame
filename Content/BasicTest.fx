float4x4 WorldViewProj : register(c0);

struct VS_INPUT
{
    float3 Position : POSITION0;
};

struct VS_OUTPUT
{
    float4 Position : SV_POSITION;
};

VS_OUTPUT MainVS(VS_INPUT input)
{
    VS_OUTPUT output;
    output.Position = mul(float4(input.Position, 1), WorldViewProj);
    return output;
}

float4 MainPS(VS_OUTPUT input) : SV_TARGET
{
    return float4(1, 0, 0, 1);
}

technique Main
{
    pass P0
    {
        VertexShader = compile vs_2_0 MainVS();
        PixelShader = compile ps_2_0 MainPS();
    }
}
