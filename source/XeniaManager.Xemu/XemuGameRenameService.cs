namespace XeniaManager.Xemu;

public static class XemuGameRenameService
{
    public static XemuGameRenameResult Rename(
        GameEntry game,
        string newName,
        string? compatibilityStatus,
        string? titleId,
        XemuMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentException.ThrowIfNullOrWhiteSpace(newName);
        ArgumentNullException.ThrowIfNull(metadata);

        string safeFileName = XemuGameFileName.FromTitle(newName);
        if (string.IsNullOrWhiteSpace(safeFileName))
        {
            throw new ArgumentException("The game title cannot be used as a file name.", nameof(newName));
        }

        if (!File.Exists(game.FilePath))
        {
            throw new FileNotFoundException("The game file was not found.", game.FilePath);
        }

        string sourcePath = Path.GetFullPath(game.FilePath);
        string directory = Path.GetDirectoryName(sourcePath)
                           ?? throw new InvalidOperationException("The game file path has no parent directory.");
        string targetPath = Path.Combine(directory, safeFileName + Path.GetExtension(sourcePath));
        bool pathUnchanged = string.Equals(sourcePath, targetPath, StringComparison.OrdinalIgnoreCase);

        if (!pathUnchanged && File.Exists(targetPath))
        {
            throw new IOException($"A game file already exists at '{targetPath}'.");
        }

        if (!pathUnchanged)
        {
            File.Move(sourcePath, targetPath);
        }

        game.Name = newName;
        game.Id = Path.GetFileNameWithoutExtension(targetPath);
        game.FilePath = targetPath;
        game.CompatibilityStatus = compatibilityStatus;
        game.TitleId = titleId;
        if (titleId != null)
        {
            game.Tag = metadata.GetTagFromTitleId(titleId);
        }

        game.BoxArtPath = metadata.GetBoxArtPath(newName);
        return new XemuGameRenameResult(sourcePath, targetPath, !pathUnchanged);
    }
}

public sealed record XemuGameRenameResult(string PreviousPath, string FilePath, bool FileWasRenamed);