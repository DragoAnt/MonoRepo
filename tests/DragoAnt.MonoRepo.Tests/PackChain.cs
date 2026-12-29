namespace DragoAnt.MonoRepo.Tests;

internal static class PackChain
{
    /// <summary>Core and Lib with new versions, and an app that still asks for the old Lib.</summary>
    public static Workspace Create(Feed feed, string core = "3.0.0", string lib = "3.0.1", string asked = "3.0.0")
    {
        var w = new Workspace(feed);
        Version("core", core);
        Version("lib", lib);
        w.Write("lib/Acme.Lib/Acme.Lib.csproj", w.Read("lib/Acme.Lib/Acme.Lib.csproj").Replace("Version=\"2.0.0\"", $"Version=\"{asked}\""));
        w.WriteApp();
        w.Tool("app", "add", "../core", "../lib", "../mix", "--at", ".");
        return w;

        void Version(string checkout, string version) => w.Write($"{checkout}/Directory.Build.props", $"<Project><PropertyGroup><Version>{version}</Version></PropertyGroup></Project>");
    }
}
