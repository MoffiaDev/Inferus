using Content.Shared._Inferus.Mothroach;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Shared.Graphics.RSI;
using Robust.Shared.Network;
using Robust.Shared.Timing;

namespace Content.Client._Inferus.Mothroach;

/// <summary>
/// Receives the mothroach activation from the server and builds the conversion queue that
/// <see cref="InferusMothroachSystem"/> drains. A manager rather than a system: client net
/// message registrations must survive entity manager restarts, so this initializes once.
/// </summary>
public sealed partial class InferusMothroachManager
{
    [Dependency] private IClientNetManager _net = default!;
    [Dependency] private IEntityManager _entMan = default!;
    [Dependency] private IResourceCache _resourceCache = default!;
    [Dependency] private IGameTiming _timing = default!;

    /// <summary>Every sprite entity to convert, in shuffled order.</summary>
    public List<EntityUid> Queue { get; } = [];

    /// <summary>Bumped on each activation so the drain system knows the queue is new.</summary>
    public int Generation { get; private set; }

    /// <summary>Real time in seconds of the current activation, for gradual effects like the ambient-sound conversion.</summary>
    public double ActivatedRealTime { get; private set; }

    /// <summary>Whether a mothroach run is active for this client.</summary>
    public bool IsActive => Generation > 0;

    private Texture[]? _roaches;

    /// <summary>
    /// The mothroach icons, for things drawn outside the sprite system: tile overlays, gas
    /// visuals, and UI icons. South-facing frames, one per variant RSI.
    /// </summary>
    public Texture[] MothroachTextures => _roaches ??= LoadMothroachTextures();

    /// <summary>A stable mothroach variant for a tile, so overlays don't flicker between frames.</summary>
    public Texture TileMothroach(Vector2i tile)
    {
        var textures = MothroachTextures;
        var hash = (tile.X * 397) ^ (tile.Y * 313);
        return textures[(hash & 0x7FFFFFFF) % textures.Length];
    }

    /// <summary>A mothroach texture for a UI icon, stable per seed string so it doesn't flicker between redraws.</summary>
    public Texture MothroachFor(string seed)
    {
        var textures = MothroachTextures;
        return textures[(seed.GetHashCode() & 0x7FFFFFFF) % textures.Length];
    }

    private Texture[] LoadMothroachTextures()
    {
        var textures = new Texture[InferusMothroachSystem.MothroachRsis.Length];
        for (var i = 0; i < textures.Length; i++)
        {
            textures[i] = Texture.Transparent;
            var path = "/Textures/" + InferusMothroachSystem.MothroachRsis[i].ToString();
            var rsi = _resourceCache.GetResource<RSIResource>(path).RSI;
            if (rsi.TryGetState("mothroach", out var state))
                textures[i] = state.GetFrames(RsiDirection.South)[0];
        }

        return textures;
    }

    public void Initialize()
    {
        _net.RegisterNetMessage<MsgMothroachify>(OnMothroachify);
    }

    private void OnMothroachify(MsgMothroachify msg)
    {
        Queue.Clear();
        foreach (var (uid, _) in _entMan.EntityQueryEnumerator<SpriteComponent>())
            Queue.Add(uid);

        // Shuffle so conversions spread across the station instead of following spawn order.
        for (var i = Queue.Count - 1; i > 0; i--)
        {
            var j = System.Random.Shared.Next(i + 1);
            (Queue[i], Queue[j]) = (Queue[j], Queue[i]);
        }

        Generation++;
        ActivatedRealTime = _timing.RealTime.TotalSeconds;
    }
}
