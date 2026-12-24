using Content.Shared.CCVar;
using Robust.Client.Graphics;
using Robust.Shared.Configuration;

namespace Content.Client._Starlight.Overlay;

public sealed partial class NullSpaceOverlay : BaseVisionOverlay
{
    [Dependency] private IConfigurationManager _configManager = default!;

    // The reduced-motion accessibility setting scales the moving parts of the effect way down:
    // the breathing, shimmer and distortion nearly stop, leaving a calm, mysterious tint.
    private const float Strength = 1.0f;
    private const float StrengthReducedMotion = 0.2f;

    public NullSpaceOverlay(ShaderPrototype shader) : base(shader)
    {
        ZIndex = (int?)OverlayZIndexes.NullSpace;
        _configManager.OnValueChanged(CCVars.ReducedMotion, SetReducedMotion, invokeImmediately: true);
    }

    private void SetReducedMotion(bool reducedMotion)
    {
        _shader.SetParameter("strength_scale", reducedMotion ? StrengthReducedMotion : Strength);
    }
}