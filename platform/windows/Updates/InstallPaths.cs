namespace YokkoNeko.Updates;

public sealed class InstallPaths(string root)
{
    public string Root { get; } = Path.GetFullPath(root);
    public string Live(string name) => SafePath(Root, name);
    public string Work(string name) => SafePath(Root, ".neko-update/" + name);
    public string Staged(string name) => Work("stage/" + name);
    public string Saved(string name) => Work("backup/" + name);

    public FileStream Lock()
    {
        var path = Work("busy");
        EnsureParent(path);
        return File.Open(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
    }

    public static void EnsureParent(string path) => Directory.CreateDirectory(Path.GetDirectoryName(path)!);

    public void ClearWork(params string[] names)
    {
        foreach (string name in names)
        {
            string folder = Work(name);
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }
    }

    private static string SafePath(string root, string relative)
    {
        string path = root;
        foreach (string part in relative.Split('/'))
        {
            if (part is "" or "." or ".." || part.Contains('\\') || part.Contains(':'))
                throw new InvalidDataException("Unsafe install path.");
            path = Path.Combine(path, part);
            try
            {
                if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("Links are not supported in the installation.");
            }
            catch (FileNotFoundException) { }
            catch (DirectoryNotFoundException) { }
        }
        return path;
    }
}
