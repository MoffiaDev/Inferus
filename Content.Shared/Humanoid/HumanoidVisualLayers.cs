using Content.Shared.Humanoid.Markings;
using Robust.Shared.Serialization;

namespace Content.Shared.Humanoid
{
    [Serializable, NetSerializable]
    public enum HumanoidVisualLayers : byte
    {
        Special, // for the cat ears
        Tail,
        TailOverlay, // markings that go ontop of tails
        Hair,
        FacialHair,
        UndergarmentTop,
        UndergarmentBottom,
        Chest,
        Head,
        Snout,
        SnoutCover, // things layered over snouts (i.e. noses)
        HeadSide, // side parts (i.e., frills)
        HeadTop,  // top parts (i.e., ears)
        Eyes,
        Eyelids,
        OverEyes,
        RArm,
        LArm,
        RHand,
        LHand,
        RLeg,
        LLeg,
        RFoot,
        LFoot,
        Tenta, // special kode arms
        Overlay,
        Handcuffs,
        StencilMask,
        Ensnare,
        Fire,

        // Inferus - append to preserve existing enum values
        TailBehind,
        TailOversuit,
        TailBehindBackpack,
        RArmExtension, // DeltaV - harpy wing extension layer
    }
}
