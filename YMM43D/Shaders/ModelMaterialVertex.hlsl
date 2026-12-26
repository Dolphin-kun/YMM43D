#include "Model.hlsli"

MODEL_PS main(MODEL_IN input, uint instance : SV_InstanceID)
{
    return MakeModelVertex(input.Pos, input.Col, input.Tex, input.Nrm, input.Tan, input.Sec, instance);
}
