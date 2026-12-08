namespace Baudwork.Core.Modes;

/// <summary>Every modem this build can actually encode and decode.</summary>
public static class ModeRegistry
{
    public static readonly IReadOnlyList<IMode> All =
        new IMode[] { CwMode.Instance }
            .Concat(Ft8Mode.All)
            .Concat(RttyMode.All)
            .Concat(PskMode.All)
            .Concat(HellMode.All)
            .Concat(OliviaMode.All)
            .Concat(SstvMode.All)
            .ToArray();

    private static readonly Dictionary<string, IMode> Index =
        All.ToDictionary(mode => mode.Id, StringComparer.Ordinal);

    public static IMode ById(string id)
        => Index.TryGetValue(id, out var mode) ? mode : CwMode.Instance;

    public static bool TryGet(string id, out IMode mode)
        => Index.TryGetValue(id, out mode!);
}
