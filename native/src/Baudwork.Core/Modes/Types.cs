namespace Baudwork.Core.Modes;

/// <summary>Families used by the mode catalogue and the engine.</summary>
public enum ModeFamily
{
    Wsjtx,
    Keyboard,
    Hell,
    Chat,
    Modern,
    Rx,
    Picture,
}

public static class ModeFamilyExtensions
{
    /// <summary>The stable key the TypeScript app and persisted settings use.</summary>
    public static string Key(this ModeFamily family) => family switch
    {
        ModeFamily.Wsjtx => "wsjtx",
        ModeFamily.Keyboard => "keyboard",
        ModeFamily.Hell => "hell",
        ModeFamily.Chat => "chat",
        ModeFamily.Modern => "modern",
        ModeFamily.Rx => "rx",
        ModeFamily.Picture => "picture",
        _ => throw new ArgumentOutOfRangeException(nameof(family)),
    };
}

public enum ModeAvailability
{
    Native,
    Catalog,
    External,
    Rx,
}

/// <summary>One user-adjustable control for a mode.</summary>
public sealed record ModeParam(
    string Key,
    string Label,
    string Unit,
    double Min,
    double Max,
    double Step,
    double Def);

/// <summary>Row-major 8-bit raster, one byte per pixel (or three for RGB).</summary>
public sealed class Raster
{
    public Raster(int width, int height, byte[] data, int channels = 1)
    {
        if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width));
        if (height <= 0) throw new ArgumentOutOfRangeException(nameof(height));
        if (channels is not (1 or 3)) throw new ArgumentOutOfRangeException(nameof(channels));
        if (data.Length < width * height * channels)
            throw new ArgumentException("Raster buffer is smaller than its dimensions.", nameof(data));

        Width = width;
        Height = height;
        Data = data;
        Channels = channels;
    }

    public int Width { get; }
    public int Height { get; }
    /// <summary>Row-major samples: one byte per pixel, or three (RGB) when Channels is 3.</summary>
    public byte[] Data { get; }
    public int Channels { get; }
}

public sealed record DecodeResult(string Text, Raster? Raster = null)
{
    public static readonly DecodeResult Empty = new(string.Empty);
}

/// <summary>A modem the engine can actually encode and decode.</summary>
public interface IMode
{
    string Id { get; }
    string Name { get; }
    string Family { get; }
    string Summary { get; }
    int Bandwidth { get; }
    double Baud { get; }
    IReadOnlyList<ModeParam> Params { get; }
    bool Image { get; }
    double? FrameSeconds { get; }
    /// <summary>Length of the UTC transmit slot, or null for unslotted modes.</summary>
    double? SlotSeconds { get; }
    int CadenceMs { get; }
    int WindowSeconds { get; }

    float[] Encode(string text, IReadOnlyDictionary<string, double> values);
    DecodeResult Decode(float[] audio, IReadOnlyDictionary<string, double> values);
    float[]? EncodeImage(Raster image, IReadOnlyDictionary<string, double> values);
}

/// <summary>Shared plumbing so each modem only writes its signal processing.</summary>
public abstract class ModeBase : IMode
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Family { get; init; } = string.Empty;
    public string Summary { get; init; } = string.Empty;
    public int Bandwidth { get; init; }
    public double Baud { get; init; }
    public IReadOnlyList<ModeParam> Params { get; init; } = Array.Empty<ModeParam>();
    public virtual bool Image => false;
    public virtual double? FrameSeconds => null;
    public virtual double? SlotSeconds => null;
    public virtual int CadenceMs { get; init; } = 400;
    public virtual int WindowSeconds { get; init; } = 8;

    public abstract float[] Encode(string text, IReadOnlyDictionary<string, double> values);

    public abstract DecodeResult Decode(float[] audio, IReadOnlyDictionary<string, double> values);

    public virtual float[]? EncodeImage(Raster image, IReadOnlyDictionary<string, double> values) => null;
}

public static class ModeParamValues
{
    public static double Get(this IReadOnlyDictionary<string, double> values, string key, double fallback)
        => values.TryGetValue(key, out var value) ? value : fallback;

    public static Dictionary<string, double> Defaults(IMode mode)
    {
        var result = new Dictionary<string, double>(mode.Params.Count, StringComparer.Ordinal);
        foreach (var param in mode.Params) result[param.Key] = param.Def;
        return result;
    }
}
