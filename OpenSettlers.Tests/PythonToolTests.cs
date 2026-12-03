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
