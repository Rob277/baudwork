namespace Baudwork.Core.Codecs;

/// <summary>Published Morse table, letters, digits and punctuation.</summary>
public static class Morse
{
    public static readonly IReadOnlyDictionary<char, string> Codes = new Dictionary<char, string>
    {
        ['A'] = ".-", ['B'] = "-...", ['C'] = "-.-.", ['D'] = "-..", ['E'] = ".",
        ['F'] = "..-.", ['G'] = "--.", ['H'] = "....", ['I'] = "..", ['J'] = ".---",
        ['K'] = "-.-", ['L'] = ".-..", ['M'] = "--", ['N'] = "-.", ['O'] = "---",
        ['P'] = ".--.", ['Q'] = "--.-", ['R'] = ".-.", ['S'] = "...", ['T'] = "-",
        ['U'] = "..-", ['V'] = "...-", ['W'] = ".--", ['X'] = "-..-", ['Y'] = "-.--",
        ['Z'] = "--..",
        ['0'] = "-----", ['1'] = ".----", ['2'] = "..---", ['3'] = "...--", ['4'] = "....-",
        ['5'] = ".....", ['6'] = "-....", ['7'] = "--...", ['8'] = "---..", ['9'] = "----.",
        ['.'] = ".-.-.-", [','] = "--..--", ['?'] = "..--..", ['/'] = "-..-.",
        ['='] = "-...-", ['+'] = ".-.-.", ['-'] = "-....-", [':'] = "---...",
        [';'] = "-.-.-.", ['\''] = ".----.", ['"'] = ".-..-.", ['('] = "-.--.",
        [')'] = "-.--.-", ['@'] = ".--.-.", ['&'] = ".-...", ['_'] = "..--.-",
        ['$'] = "...-..-", ['!'] = "-.-.--", ['%'] = "------..",
    };

    public static readonly IReadOnlyDictionary<string, char> Reverse = BuildReverse();

    private static Dictionary<string, char> BuildReverse()
    {
        var reverse = new Dictionary<string, char>(StringComparer.Ordinal);
        foreach (var (character, code) in Codes) reverse[code] = character;
        return reverse;
    }
}

/// <summary>ITA2 (Baudot), letters and figures tables, indexed by 5-bit code.</summary>
public static class Baudot
{
    public const int Ltrs = 0x1f;
    public const int Figs = 0x1b;

    private static readonly string[] Ita2Letters =
    {
        "\0", "E", "\n", "A", " ", "S", "I", "U",
        "\r", "D", "R", "J", "N", "F", "C", "K",
        "T", "Z", "L", "W", "H", "Y", "P", "Q",
        "O", "B", "G", "\0", "M", "X", "V", "\0",
    };

    private static readonly string[] Ita2Figures =
    {
        "\0", "3", "\n", "-", " ", "'", "8", "7",
        "\r", "$", "4", "\u0007", ",", "!", ":", "(",
        "5", "\"", ")", "2", "#", "6", "0", "1",
        "9", "?", "&", "\0", ".", "/", ";", "\0",
    };

    public static readonly IReadOnlyDictionary<char, int> CodeLetters = BuildLetters();
    public static readonly IReadOnlyDictionary<char, int> CodeFigures = BuildFigures();
    public static readonly IReadOnlySet<char> FiguresOnly = BuildFiguresOnly();

    private static Dictionary<char, int> BuildLetters()
    {
        var map = new Dictionary<char, int>();
        for (var code = 0; code < 32; code++)
        {
            var letter = Ita2Letters[code];
            if (letter.Length > 0 && !map.ContainsKey(letter[0])) map[letter[0]] = code;
        }
        return map;
    }

    private static Dictionary<char, int> BuildFigures()
    {
        var map = new Dictionary<char, int>();
        for (var code = 0; code < 32; code++)
        {
            var figure = Ita2Figures[code];
            if (figure.Length > 0 && !map.ContainsKey(figure[0])) map[figure[0]] = code;
        }
        return map;
    }

    private static HashSet<char> BuildFiguresOnly()
    {
        var set = new HashSet<char>();
        foreach (var character in CodeFigures.Keys)
        {
            if (!CodeLetters.ContainsKey(character)) set.Add(character);
        }
        return set;
    }

    public static string Letter(int code) => code is >= 0 and < 32 ? Ita2Letters[code] : string.Empty;

    public static string Figure(int code) => code is >= 0 and < 32 ? Ita2Figures[code] : string.Empty;
}

/// <summary>PSK31 Varicode: variable-length codes separated by "00".</summary>
public static class Varicode
{
    private static readonly Dictionary<char, string> Codes = new()
    {
        [' '] = "1", ['!'] = "111111111", ['"'] = "101011111", ['#'] = "111110101",
        ['$'] = "111011011", ['%'] = "1011010101", ['&'] = "1010111011", ['\''] = "101111111",
        ['('] = "11111011", [')'] = "11110111", ['*'] = "101101111", ['+'] = "111011111",
        [','] = "1110101", ['-'] = "110101", ['.'] = "1010111", ['/'] = "110101111",
        ['0'] = "10110111", ['1'] = "10111101", ['2'] = "11101101", ['3'] = "11111111",
        ['4'] = "101110111", ['5'] = "101011011", ['6'] = "101101011", ['7'] = "110101101",
        ['8'] = "110101011", ['9'] = "110110111", [':'] = "11110101", [';'] = "110111101",
        ['<'] = "111101101", ['='] = "1010101", ['>'] = "111010111", ['?'] = "1010101111",
        ['@'] = "1010111101",
        ['A'] = "1111101", ['B'] = "11101011", ['C'] = "10101101", ['D'] = "10110101",
        ['E'] = "1110111", ['F'] = "11011011", ['G'] = "11111101", ['H'] = "101010101",
        ['I'] = "1111111", ['J'] = "111111101", ['K'] = "101111101", ['L'] = "11010111",
        ['M'] = "10111011", ['N'] = "11011101", ['O'] = "10101011", ['P'] = "11010101",
        ['Q'] = "111011101", ['R'] = "10101111", ['S'] = "1101111", ['T'] = "1101101",
        ['U'] = "101010111", ['V'] = "110110101", ['W'] = "101011101", ['X'] = "101110101",
        ['Y'] = "101111011", ['Z'] = "1010101101",
        ['['] = "111110111", ['\\'] = "111101111", [']'] = "111111011", ['^'] = "1010111111",
        ['_'] = "101101101", ['`'] = "1011011111",
        ['a'] = "1011", ['b'] = "1011111", ['c'] = "101111", ['d'] = "101101",
        ['e'] = "11", ['f'] = "111101", ['g'] = "1011011", ['h'] = "101011",
        ['i'] = "1101", ['j'] = "111101011", ['k'] = "10111111", ['l'] = "11011",
        ['m'] = "111011", ['n'] = "1111", ['o'] = "111", ['p'] = "111111",
        ['q'] = "110111111", ['r'] = "10101", ['s'] = "10111", ['t'] = "101",
        ['u'] = "110111", ['v'] = "1111011", ['w'] = "1101011", ['x'] = "11011111",
        ['y'] = "1011101", ['z'] = "111010101",
        ['{'] = "1010110111", ['|'] = "110111011", ['}'] = "1010110101", ['~'] = "1011010111",
    };

    private static readonly Dictionary<string, char> Reverse = BuildReverse();

    private static Dictionary<string, char> BuildReverse()
    {
        var reverse = new Dictionary<string, char>(StringComparer.Ordinal);
        foreach (var (character, code) in Codes) reverse[code] = character;
        return reverse;
    }

    public static string Code(char character)
        => Codes.TryGetValue(character, out var code) ? code : Codes['?'];

    /// <summary>Text to bits, each character followed by the "00" separator.</summary>
    public static List<int> Encode(string text)
    {
        var bits = new List<int>();
        foreach (var character in text)
        {
            foreach (var bit in Code(character)) bits.Add(bit == '1' ? 1 : 0);
            bits.Add(0);
            bits.Add(0);
        }
        return bits;
    }

    public static string Decode(IEnumerable<int> bits)
    {
        var text = new System.Text.StringBuilder();
        var accumulator = new System.Text.StringBuilder();
        foreach (var bit in bits)
        {
            accumulator.Append(bit != 0 ? '1' : '0');
            if (accumulator.Length >= 2 && accumulator[^2] == '0' && accumulator[^1] == '0')
            {
                var code = accumulator.ToString(0, accumulator.Length - 2);
                if (code.Length is > 0 and <= 10 && Reverse.TryGetValue(code, out var character))
                    text.Append(character);
                accumulator.Clear();
            }
            if (accumulator.Length > 12) accumulator.Clear();
        }
        return text.ToString();
    }
}

/// <summary>5x7 Feld Hell glyphs; bit 4 is the leftmost column.</summary>
public static class HellFont
{
    public static readonly IReadOnlyDictionary<char, int[]> Glyphs = new Dictionary<char, int[]>
    {
        [' '] = new[] { 0, 0, 0, 0, 0, 0, 0 },
        ['A'] = new[] { 0x0e, 0x11, 0x11, 0x1f, 0x11, 0x11, 0x11 },
        ['B'] = new[] { 0x1e, 0x11, 0x11, 0x1e, 0x11, 0x11, 0x1e },
        ['C'] = new[] { 0x0e, 0x11, 0x10, 0x10, 0x10, 0x11, 0x0e },
        ['D'] = new[] { 0x1e, 0x11, 0x11, 0x11, 0x11, 0x11, 0x1e },
        ['E'] = new[] { 0x1f, 0x10, 0x10, 0x1e, 0x10, 0x10, 0x1f },
        ['F'] = new[] { 0x1f, 0x10, 0x10, 0x1e, 0x10, 0x10, 0x10 },
        ['G'] = new[] { 0x0e, 0x11, 0x10, 0x17, 0x11, 0x11, 0x0f },
        ['H'] = new[] { 0x11, 0x11, 0x11, 0x1f, 0x11, 0x11, 0x11 },
        ['I'] = new[] { 0x0e, 0x04, 0x04, 0x04, 0x04, 0x04, 0x0e },
        ['J'] = new[] { 0x07, 0x02, 0x02, 0x02, 0x02, 0x12, 0x0c },
        ['K'] = new[] { 0x11, 0x12, 0x14, 0x18, 0x14, 0x12, 0x11 },
        ['L'] = new[] { 0x10, 0x10, 0x10, 0x10, 0x10, 0x10, 0x1f },
        ['M'] = new[] { 0x11, 0x1b, 0x15, 0x15, 0x11, 0x11, 0x11 },
        ['N'] = new[] { 0x11, 0x19, 0x15, 0x13, 0x11, 0x11, 0x11 },
        ['O'] = new[] { 0x0e, 0x11, 0x11, 0x11, 0x11, 0x11, 0x0e },
        ['P'] = new[] { 0x1e, 0x11, 0x11, 0x1e, 0x10, 0x10, 0x10 },
        ['Q'] = new[] { 0x0e, 0x11, 0x11, 0x11, 0x15, 0x12, 0x0d },
        ['R'] = new[] { 0x1e, 0x11, 0x11, 0x1e, 0x14, 0x12, 0x11 },
        ['S'] = new[] { 0x0f, 0x10, 0x10, 0x0e, 0x01, 0x01, 0x1e },
        ['T'] = new[] { 0x1f, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04 },
        ['U'] = new[] { 0x11, 0x11, 0x11, 0x11, 0x11, 0x11, 0x0e },
        ['V'] = new[] { 0x11, 0x11, 0x11, 0x11, 0x11, 0x0a, 0x04 },
        ['W'] = new[] { 0x11, 0x11, 0x11, 0x15, 0x15, 0x1b, 0x11 },
        ['X'] = new[] { 0x11, 0x11, 0x0a, 0x04, 0x0a, 0x11, 0x11 },
        ['Y'] = new[] { 0x11, 0x11, 0x0a, 0x04, 0x04, 0x04, 0x04 },
        ['Z'] = new[] { 0x1f, 0x01, 0x02, 0x04, 0x08, 0x10, 0x1f },
        ['0'] = new[] { 0x0e, 0x11, 0x13, 0x15, 0x19, 0x11, 0x0e },
        ['1'] = new[] { 0x04, 0x0c, 0x04, 0x04, 0x04, 0x04, 0x0e },
        ['2'] = new[] { 0x0e, 0x11, 0x01, 0x02, 0x04, 0x08, 0x1f },
        ['3'] = new[] { 0x1f, 0x02, 0x04, 0x02, 0x01, 0x11, 0x0e },
        ['4'] = new[] { 0x02, 0x06, 0x0a, 0x12, 0x1f, 0x02, 0x02 },
        ['5'] = new[] { 0x1f, 0x10, 0x1e, 0x01, 0x01, 0x11, 0x0e },
        ['6'] = new[] { 0x06, 0x08, 0x10, 0x1e, 0x11, 0x11, 0x0e },
        ['7'] = new[] { 0x1f, 0x01, 0x02, 0x04, 0x08, 0x08, 0x08 },
        ['8'] = new[] { 0x0e, 0x11, 0x11, 0x0e, 0x11, 0x11, 0x0e },
        ['9'] = new[] { 0x0e, 0x11, 0x11, 0x0f, 0x01, 0x02, 0x0c },
        ['.'] = new[] { 0, 0, 0, 0, 0, 0x0c, 0x0c },
        [','] = new[] { 0, 0, 0, 0, 0x0c, 0x04, 0x08 },
        ['?'] = new[] { 0x0e, 0x11, 0x01, 0x02, 0x04, 0, 0x04 },
        ['/'] = new[] { 0x01, 0x01, 0x02, 0x04, 0x08, 0x10, 0x10 },
        ['-'] = new[] { 0, 0, 0, 0x1f, 0, 0, 0 },
        [':'] = new[] { 0, 0x0c, 0x0c, 0, 0x0c, 0x0c, 0 },
        ['\''] = new[] { 0x0c, 0x04, 0x08, 0, 0, 0, 0 },
        ['('] = new[] { 0x02, 0x04, 0x08, 0x08, 0x08, 0x04, 0x02 },
        [')'] = new[] { 0x08, 0x04, 0x02, 0x02, 0x02, 0x04, 0x08 },
        ['='] = new[] { 0, 0, 0x1f, 0, 0x1f, 0, 0 },
        ['+'] = new[] { 0, 0x04, 0x04, 0x1f, 0x04, 0x04, 0 },
        ['!'] = new[] { 0x04, 0x04, 0x04, 0x04, 0x04, 0, 0x04 },
        ['"'] = new[] { 0x0a, 0x0a, 0, 0, 0, 0, 0 },
        ['$'] = new[] { 0x04, 0x0f, 0x14, 0x0e, 0x05, 0x1e, 0x04 },
        ['@'] = new[] { 0x0e, 0x11, 0x01, 0x0d, 0x15, 0x15, 0x0e },
        ['&'] = new[] { 0x0c, 0x12, 0x14, 0x08, 0x15, 0x12, 0x0d },
        ['#'] = new[] { 0x0a, 0x0a, 0x1f, 0x0a, 0x1f, 0x0a, 0x0a },
    };
}
