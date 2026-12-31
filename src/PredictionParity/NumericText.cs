namespace PredictionParity;

internal static class NumericText
{
    // Call only after parsing succeeds and the result is zero.
    internal static bool HasNonzeroSignificand(ReadOnlySpan<char> text)
    {
        foreach (var character in text)
        {
            if (character is 'e' or 'E') break;
            if (character is >= '1' and <= '9') return true;
        }

        return false;
    }
}
