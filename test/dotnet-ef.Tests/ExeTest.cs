// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Tools;

public class ExeTest
{
    [Fact]
    public void ToArguments_works()
    {
        var result = ToArguments(
        [
            "",
            "Good",
            "Good\\",
            "Needs quotes",
            "Needs escaping\\",
            "Needs escaping\\\\",
            "Needs \"escaping\"",
            "Needs \\\"escaping\"",
            "Needs escaping\\\\too"
        ]);

        Assert.Equal(
            "\"\" "
            + "Good "
            + "Good\\ "
            + "\"Needs quotes\" "
            + "\"Needs escaping\\\\\" "
            + "\"Needs escaping\\\\\\\\\" "
            + "\"Needs \\\"escaping\\\"\" "
            + "\"Needs \\\\\\\"escaping\\\"\" "
            + "\"Needs escaping\\\\too\"",
            result);
    }

    [Fact]
    public void ToArguments_escapes_quotes_in_arguments_without_spaces()
        => Assert.Equal(
            "\"{\\\"tenant\\\":\\\"blue\\\"}\" \"say\\\\\\\"hi\" plain",
            ToArguments(["{\"tenant\":\"blue\"}", "say\\\"hi", "plain"]));

    [Fact]
    public void ToArguments_does_not_escape_UNC_prefix()
        => Assert.Equal(
            "\"\\\\FILESERVER\\DevShare\\Sample Solution\\Api Project.csproj\"",
            ToArguments(["\\\\FILESERVER\\DevShare\\Sample Solution\\Api Project.csproj"]));

    [Fact]
    public void ToArguments_quotes_tabs()
        => Assert.Equal(
            "\"a\tb\" plain",
            ToArguments(["a\tb", "plain"]));

    [Fact]
    public void SplitArguments_splits_inline_arguments()
        => Assert.Equal(
            ["-p:BUILD_FLAVOR=custom", "-p:Foo=bar baz", "-p:Quote=\"x\"", "--arch", "arm64"],
            Exe.SplitArguments("  -p:BUILD_FLAVOR=custom \"-p:Foo=bar baz\"  -p:Quote=\\\"x\\\" --arch arm64 ", "work"));

    [Fact]
    public void SplitArguments_handles_backslashes_before_quotes()
        => Assert.Equal(
            ["-p:BaseOutputPath=C:\\Build Output\\", "-p:Other=value", "-p:Quote=\\\"x", "C:\\a\\b"],
            Exe.SplitArguments(
                "\"-p:BaseOutputPath=C:\\Build Output\\\\\" -p:Other=value -p:Quote=\\\\\\\"x C:\\a\\b", "work"));

    [Fact]
    public void SplitArguments_passes_response_file_through_with_full_path()
    {
        var workingDirectory = Path.GetTempPath();

        Assert.Equal(
            ["@" + Path.Combine(workingDirectory, "build.rsp")],
            Exe.SplitArguments("@build.rsp", workingDirectory));
    }

    private static string ToArguments(IReadOnlyList<string> args)
        => (string)typeof(Exe).GetMethod("ToArguments", BindingFlags.Static | BindingFlags.Public)!
            .Invoke(null, [args])!;
}
