#include "Standard.hlsli"

PS_IN main(VS_IN input, uint instance : SV_InstanceID)
{
    return MakeVertex(input.Pos, input.Col, input.Tex, input.Nrm, instance);
}
