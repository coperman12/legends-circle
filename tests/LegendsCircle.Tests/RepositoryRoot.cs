namespace LegendsCircle.Tests;

internal static class RepositoryRoot
{
    public static readonly string Path = Find();

    private static string Find()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(System.IO.Path.Combine(folder.FullName, "LegendsCircle.slnx")))
        {
            folder = folder.Parent ?? throw new InvalidOperationException("LegendsCircle.slnx was not found above the test folder.");
        }

        return folder.FullName;
    }
}
