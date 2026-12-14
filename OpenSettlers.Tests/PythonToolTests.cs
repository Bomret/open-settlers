using System;
using System.Diagnostics;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests;

// The shared python-spawn helper: a missing python3 fails the test with the hint to run mise install
// (docs/agents/verification.md), and the child's environment is the one the caller sets.
[TestClass]
public sealed class PythonToolTests
{
    string _folder = "";

    [TestInitialize]
    public void Initialize()
    {
        _folder = Path.Combine(Path.GetTempPath(), "python-tool-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_folder);
    }

    [TestCleanup]
    public void Cleanup() => Directory.Delete(_folder, true);

    [TestMethod]
    public void AMissingPython3FailsTheTestWithTheMiseInstallHint()
    {
        var exception = FluentActions
            .Invoking(() => PythonTool.Resolve(_folder))
            .Should()
            .ThrowExactly<AssertFailedException>()
            .Which;

        exception.Message.Should().Contain("mise install");
    }

    [TestMethod]
    public void APython3ThatCannotBeStartedFailsTheTestWithTheMiseInstallHint()
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Inconclusive("a file without the execute bit is a Unix case");
            return;
        }

        var script = Path.Combine(_folder, "python3");
        File.WriteAllText(script, "#!/bin/sh\n");
        File.SetUnixFileMode(script, UnixFileMode.UserRead | UnixFileMode.UserWrite);

        var exception = FluentActions
            .Invoking(() => PythonTool.Start(new ProcessStartInfo(script)))
            .Should()
            .ThrowExactly<AssertFailedException>()
            .Which;

        exception.Message.Should().Contain("mise install");
    }

    [TestMethod]
    public void AStartFailureNamesItsCauseBesideTheHint()
    {
        var missing = Path.Combine(_folder, "no-such-directory");

        var exception = FluentActions
            .Invoking(() => PythonTool.Start(new ProcessStartInfo("sh") { WorkingDirectory = missing }))
            .Should()
            .ThrowExactly<AssertFailedException>()
            .Which;

        exception.Message.Should().Contain("mise install");
        exception.Message.Should().Contain(missing, because: "the cause: the working directory that does not exist");
    }

    [TestMethod]
    public void AnEmptyPathFailsTheTestWithTheMiseInstallHint()
    {
        var exception = FluentActions
            .Invoking(() => PythonTool.Resolve(""))
            .Should()
            .ThrowExactly<AssertFailedException>()
            .Which;

        exception.Message.Should().Contain("mise install");
    }

    [TestMethod]
    public void APython3OnThePathIsFoundAsItsFullPath()
    {
        var name = OperatingSystem.IsWindows() ? "python3.exe" : "python3";
        File.WriteAllText(Path.Combine(_folder, name), "");

        PythonTool.Resolve(_folder).Should().Be(Path.Combine(_folder, name));
    }

    [TestMethod]
    public void TheChildGetsNoSiedlerDirUnlessTheCallerPassesOne()
    {
        var script = Path.Combine(_folder, "env.py");
        File.WriteAllText(script, "import os, sys\nprint(os.environ.get('SIEDLER_DIR', 'unset'))\n");
        PythonTool.Run(_folder, [script]).Stdout.Trim().Should().Be("unset", because: "whatever the host sets");
        PythonTool.Run(_folder, [script], siedlerDir: "given").Stdout.Trim().Should().Be("given");
    }

    // A tool's non-ASCII output reads back unchanged on every host. -I ignores PYTHONUTF8 and PYTHONIOENCODING, so the helper
    // turns UTF-8 Mode on with -X utf8 and reads both pipes as UTF-8. Without it, Windows writes the pipes in the locale's code
    // page and .NET decodes them with the console's. The case runs the child under the Latin-1 locale where the host has one
    // (macOS names it en_US.ISO8859-1), which fails the same way; a host without that locale falls back to the C locale, where
    // Python turns UTF-8 Mode on by itself, and only the Windows CI runner shows the defect. The python source is ASCII with
    // escapes, so the script file's encoding plays no part.
    [TestMethod]
    public void ANonAsciiLineReadsBackUnchangedFromStdoutAndStderrThroughRunAndRunOnPath()
    {
        const string Line = "ßé東";
        var script = Path.Combine(_folder, "non-ascii.py");
        File.WriteAllText(
            script,
            "import sys\nprint('\\u00df\\u00e9\\u6771')\nprint('\\u00df\\u00e9\\u6771', file=sys.stderr)\n"
        );
        var before = Environment.GetEnvironmentVariable("LC_ALL");
        Environment.SetEnvironmentVariable("LC_ALL", "en_US.ISO8859-1");
        try
        {
            foreach (
                var run in new[]
                {
                    PythonTool.Run(_folder, [script]),
                    PythonTool.RunOnPath(_folder, [script], [], null),
                }
            )
            {
                run.Exit.Should().Be(0, because: run.Stderr);
                run.Stdout.Should().Be(Line + "\n");
                run.Stderr.Should().Be(Line + "\n");
            }
        }
        finally
        {
            Environment.SetEnvironmentVariable("LC_ALL", before);
        }
    }

    // A git hook runs the suite with GIT_DIR set; the tool's git must not resolve that repository. The case sets GIT_DIR on
    // the test process for the run and restores it.
    [TestMethod]
    public void TheChildGetsNoGitVariableOfTheHost()
    {
        var script = Path.Combine(_folder, "env.py");
        File.WriteAllText(script, "import os\nprint(sorted(k for k in os.environ if k.startswith('GIT_')))\n");
        var before = Environment.GetEnvironmentVariable("GIT_DIR");
        Environment.SetEnvironmentVariable("GIT_DIR", _folder);
        try
        {
            PythonTool.Run(_folder, [script]).Stdout.Trim().Should().Be("[]");
            PythonTool.RunOnPath(_folder, [script], [], null).Stdout.Trim().Should().Be("[]");
        }
        finally
        {
            Environment.SetEnvironmentVariable("GIT_DIR", before);
        }
    }
}
