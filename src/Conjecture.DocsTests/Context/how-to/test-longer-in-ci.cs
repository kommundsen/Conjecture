internal static class Parser
{
    public static bool TryParse(string text, out int value) => int.TryParse(text, out value);
}
