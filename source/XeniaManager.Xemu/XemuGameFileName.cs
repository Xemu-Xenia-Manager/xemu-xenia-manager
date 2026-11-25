namespace XeniaManager.Xemu;

public static class XemuGameFileName
{
    public static string FromTitle(string title)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);

        char[] invalidCharacters = Path.GetInvalidFileNameChars();
        char[] safeCharacters = title
            .Select(character => invalidCharacters.Contains(character) ? ' ' : character)
            .ToArray();

        string normalized = string.Join(
            " ",
            new string(safeCharacters).Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return normalized.TrimEnd(' ', '.');
    }
}
