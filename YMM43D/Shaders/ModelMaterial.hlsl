#include "Model.hlsli"

MODEL_PS VSMain(MODEL_IN input, uint instance : SV_InstanceID)
{
    return MakeModelVertex(input.Pos, input.Col, input.Tex, input.Nrm, input.Tan, instance);
}

float4 PSMain(MODEL_PS input) : SV_TARGET
{
    return ShadeModel(input);
}
