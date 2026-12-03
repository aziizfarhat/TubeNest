using System.Diagnostics;
using System.Reflection;
using TubeNest.Infrastructure;

namespace TubeNest.Tests;

public class AppInfoTests
{
    [Fact]
    public void Version_is_read_from_the_assembly_informational_version()
    {
        var assembly = typeof(AppInfo).Assembly;
        var informational = assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
            .InformationalVersion;
        Assert.False(string.IsNullOrWhiteSpace(informational));

        var metadata = informational!.IndexOf('+');
        var expected = metadata >= 0 ? informational[..metadata] : informational;

        Assert.Equal(expected, AppInfo.Version);
        Assert.NotEqual("unknown", AppInfo.Version);
    }

    [Fact]
    public void Display_version_is_the_semantic_version_with_a_v_prefix()
    {
        Assert.Equal("v" + AppInfo.Version, AppInfo.DisplayVersion);
    }

    [Fact]
    public void Assembly_and_file_versions_are_derived_from_the_same_version()
    {
        var assembly = typeof(AppInfo).Assembly;
        var assemblyVersion = assembly.GetName().Version;
        var fileVersion = FileVersionInfo.GetVersionInfo(assembly.Location).FileVersion;

        Assert.NotNull(assemblyVersion);
        Assert.Equal(AppInfo.Version, assemblyVersion!.ToString(3));
        Assert.NotNull(fileVersion);
        Assert.Equal(AppInfo.Version, string.Join('.', fileVersion!.Split('.')[..3]));
    }
}
