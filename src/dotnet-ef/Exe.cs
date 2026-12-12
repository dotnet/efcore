// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Diagnostics;
using System.Text;

namespace Microsoft.EntityFrameworkCore.Tools;

internal static class Exe
{
    public static int Run(
        string executable,
        IReadOnlyList<string> args,
        string? workingDirectory = null,
        Action<string?>? handleOutput = null,
        Action<string?>? handleError = null,
        Action<string>? processCommandLine = null,
        Encoding? outputEncoding = null)
    {
        var arguments = ToArguments(args);

        processCommandLine ??= Reporter.WriteVerbose;
        processCommandLine(executable + " " + arguments);

        var startInfo = CreateStartInfo(
            executable, arguments, workingDirectory, handleOutput != null, handleError != null, outputEncoding);

        var process = new Process { StartInfo = startInfo };

        if (handleOutput != null)
        {
            process.OutputDataReceived += (sender, args) => handleOutput(args.Data);
        }

        if (handleError != null)
        {
            process.ErrorDataReceived += (sender, args) => handleError(args.Data);
        }

        process.Start();

        if (handleOutput != null)
        {
            process.BeginOutputReadLine();
        }

        if (handleError != null)
        {
            process.BeginErrorReadLine();
        }

        process.WaitForExit();

        return process.ExitCode;
    }

    // 'outputEncoding' is how the redirected streams are decoded; null keeps the platform default.
    internal static ProcessStartInfo CreateStartInfo(
        string executable,
        string arguments,
        string? workingDirectory,
        bool redirectOutput,
        bool redirectError,
        Encoding? outputEncoding)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = executable,
            Arguments = arguments,
            UseShellExecute = false,
            RedirectStandardOutput = redirectOutput,
            RedirectStandardError = redirectError
        };

        if (workingDirectory != null)
        {
            startInfo.WorkingDirectory = workingDirectory;
        }

        if (outputEncoding != null)
        {
            if (redirectOutput)
            {
                startInfo.StandardOutputEncoding = outputEncoding;
            }

            if (redirectError)
            {
                startInfo.StandardErrorEncoding = outputEncoding;
            }
        }

        return startInfo;
    }

    // Splits a value passed to --build-args or --publish-args into separate arguments. A value starting with '@'
    // is a response file; dotnet build/publish read it themselves, so it's passed through as a single argument.
    public static List<string> SplitArguments(string value, string workingDirectory)
    {
        var args = new List<string>();
        if (value.StartsWith("@", StringComparison.Ordinal))
        {
            args.Add("@" + Path.GetFullPath(Path.Combine(workingDirectory, value.Substring(1))));

            return args;
        }

        var current = new StringBuilder();
        var hasCurrent = false;
        var inQuotes = false;
        for (var i = 0; i < value.Length; i++)
        {
            var c = value[i];
            if (c == '\\')
            {
                // Same rules as Windows: backslashes are only special before a quote, where each pair is one
                // backslash and an odd one left over makes the quote literal.
                var backslashes = 1;
                while (i + backslashes < value.Length
                    && value[i + backslashes] == '\\')
                {
                    backslashes++;
                }

                i += backslashes - 1;
                if (i + 1 < value.Length
                    && value[i + 1] == '"')
                {
                    current.Append('\\', backslashes / 2);
                    if (backslashes % 2 == 1)
                    {
                        current.Append('"');
                        i++;
                    }
                }
                else
                {
                    current.Append('\\', backslashes);
                }

                hasCurrent = true;
            }
            else if (c == '"')
            {
                inQuotes = !inQuotes;
                hasCurrent = true;
            }
            else if (char.IsWhiteSpace(c) && !inQuotes)
            {
                if (hasCurrent)
                {
                    args.Add(current.ToString());
                    current.Clear();
                    hasCurrent = false;
                }
            }
            else
            {
                current.Append(c);
                hasCurrent = true;
            }
        }

        if (hasCurrent)
        {
            args.Add(current.ToString());
        }

        return args;
    }

    public static string ToArguments(IReadOnlyList<string> args)
    {
        var builder = new StringBuilder();
        for (var i = 0; i < args.Count; i++)
        {
            if (i != 0)
            {
                builder.Append(' ');
            }

            if (args[i].Length == 0)
            {
                builder.Append("\"\"");

                continue;
            }

            if (args[i].IndexOf(' ') == -1 && args[i].IndexOf('"') == -1)
            {
                builder.Append(args[i]);

                continue;
            }

            builder.Append('"');

            var pendingBackslashes = 0;
            for (var j = 0; j < args[i].Length; j++)
            {
                switch (args[i][j])
                {
                    case '\"':
                        if (pendingBackslashes != 0)
                        {
                            builder.Append('\\', pendingBackslashes * 2);
                            pendingBackslashes = 0;
                        }

                        builder.Append("\\\"");
                        break;

                    case '\\':
                        pendingBackslashes++;
                        break;

                    default:
                        if (pendingBackslashes != 0)
                        {
                            builder.Append('\\', pendingBackslashes);
                            pendingBackslashes = 0;
                        }

                        builder.Append(args[i][j]);
                        break;
                }
            }

            if (pendingBackslashes != 0)
            {
                builder.Append('\\', pendingBackslashes * 2);
            }

            builder.Append('"');
        }

        return builder.ToString();
    }
}
