using System.Text.Json;
using System.Text.RegularExpressions;

namespace Demo.Fp0801_SerializerAndRegex;

[Fprog.FunctionalCore]
public sealed record Order(string Id);

[Fprog.FunctionalCore]
public static class Boundary
{
    // B14: JsonException for malformed text; the serializer works by reflection.
    public static Order Read(string json) => JsonSerializer.Deserialize<Order>(json) ?? new Order(""); // expect: FP0801

    // B15: the static Regex methods read the process-wide default match timeout (AppContext setting
    // REGEX_DEFAULT_MATCH_TIMEOUT), so the same text can match in one process and throw RegexMatchTimeoutException in
    // another.
    public static bool HasCode(string text, string code)
        => Regex.IsMatch(text, "^" + Regex.Escape(code) + @"-[0-9]{4}\z"); // expect: FP0801, FP0801

    // C6: follows the current culture. For input "I" and letter "i" the result is True under en-US and False under tr-TR.
    // Regex.Escape makes the letter literal text.
    public static bool HasLetter(string input, string letter)
        => Regex.IsMatch(input, Regex.Escape(letter), RegexOptions.IgnoreCase); // expect: FP0801, FP0801, FP0801
}
