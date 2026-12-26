namespace YMM43D.Graphics.Models.Presets
{
    internal sealed record PresetMotion(string Name, float Duration, Func<HumanBody, float, Posture> At);
}
