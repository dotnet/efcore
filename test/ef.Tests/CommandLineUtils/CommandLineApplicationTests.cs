// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.DotNet.Cli.CommandLine;

public class CommandLineApplicationTests
{
    [Fact]
    public void Execute_can_parse_multiple_arguments()
    {
        var app = new CommandLineApplication();
        var one = app.Argument("<ONE>", "Argument one.");
        var two = app.Argument("<TWO>", "Argument two.");
        app.OnExecute(_ =>
        {
            Assert.Equal("1", one.Value);
            Assert.Equal("2", two.Value);

            return 0;
        });

        app.Execute("1", "2");
    }

    [Fact]
    public void Execute_does_not_expand_response_file_passed_to_pass_through_option()
    {
        var responseFile = Path.GetTempFileName();
        File.WriteAllLines(responseFile, ["--other", "value"]);
        try
        {
            var app = new CommandLineApplication { HandleResponseFiles = true };
            CommandOption? passThrough = null;
            CommandOption? other = null;
            app.Command(
                "sub", c =>
                {
                    passThrough = c.Option("--args <ARGS>", "Pass-through option.");
                    passThrough.PassThroughResponseFile = true;
                    other = c.Option("--other <VALUE>", "Other option.");
                    c.OnExecute(_ => 0);
                });

            app.Execute("sub", "--args", "@" + responseFile, "@" + responseFile);

            Assert.Equal("@" + responseFile, passThrough!.Value());
            Assert.Equal("value", other!.Value());
        }
        finally
        {
            File.Delete(responseFile);
        }
    }

    [Fact]
    public void Execute_does_not_expand_response_file_when_pass_through_option_ends_previous_response_file()
    {
        var efResponseFile = Path.GetTempFileName();
        var buildResponseFile = Path.GetTempFileName();
        File.WriteAllLines(efResponseFile, ["sub", "--args"]);
        File.WriteAllLines(buildResponseFile, ["--other", "value"]);
        try
        {
            var app = new CommandLineApplication { HandleResponseFiles = true };
            CommandOption? passThrough = null;
            CommandOption? other = null;
            app.Command(
                "sub", c =>
                {
                    passThrough = c.Option("--args <ARGS>", "Pass-through option.");
                    passThrough.PassThroughResponseFile = true;
                    other = c.Option("--other <VALUE>", "Other option.");
                    c.OnExecute(_ => 0);
                });

            app.Execute("@" + efResponseFile, "@" + buildResponseFile);

            Assert.Equal("@" + buildResponseFile, passThrough!.Value());
            Assert.Null(other!.Value());
        }
        finally
        {
            File.Delete(efResponseFile);
            File.Delete(buildResponseFile);
        }
    }
}
