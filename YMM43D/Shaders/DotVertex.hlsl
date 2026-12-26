#include "Standard.hlsli"

#define DotSize Surface.yz
#define DotLift Surface.w

PS_IN main(VS_IN input)
{
    PS_IN output = MakeVertex(input.Pos, input.Col, input.Tex, input.Nrm, 0);

    output.Pos.xy += input.Tex * DotSize * output.Pos.w;
    output.Pos.z += DotLift;

    return output;
}
