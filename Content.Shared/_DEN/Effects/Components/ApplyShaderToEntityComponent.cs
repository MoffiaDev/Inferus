using Robust.Shared.GameStates;
using Robust.Shared.Utility;

namespace Content.Shared._DEN.Effects.Components;


/// <summary>
/// Applies a shader with the given parameters to an entity's sprite using SpriteSystem's SetPostShader method. 
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class ApplyShaderToEntityComponent : Component
{
    /// <summary>
    /// Whether the shader is currently enabled.
    /// </summary>
    [DataField("enabled")]
    [ViewVariables(VVAccess.ReadWrite)]
    [AutoNetworkedField]
    public bool Enabled = true;

    /// <summary>
    /// The id of the shader prototype to be applied to the entity.
    /// </summary>
    [DataField("shaderProto", required: true)]
    [ViewVariables(VVAccess.ReadWrite)]
    [AutoNetworkedField]
    public string ShaderPrototypeId = ""; // ProtoId<ShaderPrototype> is not available in Shared, so the prototype ID needs to be resolved in the system with TryIndex

    /// <summary>
    /// Whether or not to pass the screen texture to the shader. This might have a fairly significant performance impact with a lot of shaded entities on screen.
    /// </summary>
    [DataField("passScreen")]
    [ViewVariables(VVAccess.ReadWrite)]
    [AutoNetworkedField]
    public bool PassScreenTexture = false;

    /// <summary>
    /// Should this shader be applied before or after all outline shaders?
    /// </summary>
    [DataField("applyBeforeOutlines")]
    [ViewVariables(VVAccess.ReadWrite)]
    [AutoNetworkedField]
    public bool ApplyBeforeOutlines = true;

    /// <summary>
    /// The prebaked noise texture to pass to the shader as a parameter every time it's applied to an entity. Defaults to Perlin-type noise.
    /// </summary>
    [DataField("noiseTexturePath")]
    public ResPath NoiseTexturePath = new("/Textures/Parallaxes/noise.png"); //TODO upstream change: make the params field on ShaderPrototype accept textures. 

    /// <summary>
    /// The shader parameters, a dict constructed like "uniformName": value
    /// You will need to look into the actual shader's code for parameter names and what kind of values they take.
    /// Due to the prototype parser's limitations, without creating a whole new prototype just for shader parameters (which would be kind of redundant as ShaderPrototype already has a field for those) this only accepts floating point values.
    /// </summary>
    [DataField("shaderParams")]
    [ViewVariables(VVAccess.ReadWrite)]
    [AutoNetworkedField]
    public Dictionary<string, float> ShaderParameters = new Dictionary<string, float> { };

}
