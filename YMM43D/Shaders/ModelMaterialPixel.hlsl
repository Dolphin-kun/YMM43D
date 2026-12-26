#include "Model.hlsli"

float4 main(MODEL_PS input) : SV_TARGET
{
    return ShadeModel(input);
}
