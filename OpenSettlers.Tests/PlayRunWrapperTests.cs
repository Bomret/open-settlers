using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.Versioning;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests;

// tools/play-run.sh runs in a throwaway git repository against a fake mise (PLAY_RUN_MISE), a fake Godot
// (PLAY_RUN_GODOT) and a fake dotnet (PLAY_RUN_DOTNET). The fake mise logs a call and runs the command after
// `exec --`. The fake Godot counts its calls, waits until the FAKE_GATE file exists (when set), writes a dump,
// two named shots, numbered frames, a WAV and log lines, and exits with FAKE_STATUS. A call with --minimized (the
// hidden run of repro mode) waits on the FAKE_HIDDEN_GATE file instead when that is set, rewrites or adds the files
// FAKE_HIDDEN_CHANGE names, removes FAKE_HIDDEN_DROP, prints the line FAKE_HIDDEN_SAYS holds, prints the never-hidden
// line (PlayDriver.NeverHiddenLine) when FAKE_HIDDEN_DRAWN is 1, and exits with FAKE_HIDDEN_STATUS when set. The fake dotnet exits with
// FAKE_BUILD_STATUS. Both append their name and arguments to the order file. A test that needs two calls to
// overlap holds the gate shut and polls for the effect it waits on, so it depends on no sleep and no clock.
// The git fixture repository is built once per class and copied for each test. tools/play-run.sh is a POSIX
// shell script. A call whose arguments name no --content gets --content content/basic appended, unless the test
// passes no content folder.
[TestClass]
[OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)]
public class PlayRunWrapperTests
{
    const string Siedler = "/games/The Settlers";

    const string FakeMise = """
        #!/bin/sh
        echo mise >> "$FAKE_DIR/mise.log"
        [ "$1" = exec ] && shift
        [ "$1" = -- ] && shift
        exec "$@"
        """;

    const string FakeGodot = """
        #!/bin/sh
        if [ "$1" = --version ]; then
          [ "${FAKE_VERSION_FAIL:-}" = 1 ] && exit 1
          echo "${FAKE_VERSION:-4.7.2.stable.mono}"
          exit 0
        fi
        echo call >> "$FAKE_DIR/calls"
        echo godot >> "$FAKE_DIR/order"
        printf '%s\n' "$@" > "$FAKE_DIR/args"
        printf '%s\n' "$@" > "$FAKE_DIR/args.$(wc -l < "$FAKE_DIR/calls" | tr -d ' ')"
        prev=
        hidden=
        for a; do
          [ "$prev" = --write-movie ] && out=$(dirname "$a")
          [ "$a" = --minimized ] && hidden=1
          prev=$a
        done
        gate=${FAKE_GATE:-}
        [ -n "$hidden" ] && [ -n "${FAKE_HIDDEN_GATE:-}" ] && gate=$FAKE_HIDDEN_GATE
        i=0
        while [ -n "$gate" ] && [ ! -e "$gate" ] && [ $i -lt 2400 ]; do
          sleep 0.05
          i=$((i + 1))
        done
        echo "state ${FAKE_MARK:-1}" > "$out/end.txt"
        echo shot > "$out/start.png"
        echo shot > "$out/42.png"
        echo frame > "$out/frame00000000.png"
        echo frame > "$out/frame00000001.png"
        echo wav > "$out/frame.wav"
        echo "WARN: a warning"
        echo "plain output"
        echo "ERROR: an error" >&2
        status=${FAKE_STATUS:-0}
        if [ -n "$hidden" ]; then
          for f in ${FAKE_HIDDEN_CHANGE:-}; do echo changed > "$out/$f"; done
          [ -n "${FAKE_HIDDEN_DROP:-}" ] && rm -f "$out/$FAKE_HIDDEN_DROP"
          [ -n "${FAKE_HIDDEN_SAYS:-}" ] && echo "$FAKE_HIDDEN_SAYS"
          [ "${FAKE_HIDDEN_DRAWN:-}" = 1 ] && echo "WARN play run: the window was never hidden"
          status=${FAKE_HIDDEN_STATUS:-$status}
        fi
        exit "$status"
        """;

    const string FakeDotnet = """
        #!/bin/sh
        echo "dotnet $*" >> "$FAKE_DIR/order"
        echo "build output"
        exit "${FAKE_BUILD_STATUS:-0}"
        """;

    static string _templateRoot = "";

    string _root = "";
    string _repo = "";
    string _fake = "";

    [UnsupportedOSPlatform("windows")]
    static void Executable(string path, string text)
    {
        File.WriteAllText(path, text);
        File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }

    static void CopyTree(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var dir in Directory.EnumerateDirectories(from, "*", SearchOption.AllDirectories))
        {
            Directory.CreateDirectory(Path.Combine(to, Path.GetRelativePath(from, dir)));
        }

        foreach (var file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
        {
            File.Copy(file, Path.Combine(to, Path.GetRelativePath(from, file)));
        }
    }

    [ClassInitialize]
    public static void BuildFixture(TestContext _)
    {
        _templateRoot = Path.Combine(Path.GetTempPath(), "play-run-fixture-" + Guid.NewGuid().ToString("N"));
        var repo = Path.Combine(_templateRoot, "repo");
        void Put(string path, string text)
        {
            var full = Path.Combine(repo, path);
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            File.WriteAllText(full, text);
        }

        Put("tools/play-run.sh", File.ReadAllText(Path.Combine(RepoRoot(), "tools", "play-run.sh")));
        Put("src/Game.cs", "class Game {}");
        Put("scenes/main.tscn", "[scene]");
        Put("project.godot", "config");
        Put("OpenSettlers.csproj", "<Project />");
        Put("global.json", "{}");
        Put("Directory.Build.props", "<Project />");
        Put("play/demo.play", "wait 1");
        Put("play/.cache.play", "wait 1");
        Put("content/basic/manifest.json", "{}");
        Put("README.md", "readme");
        Put("docs/T.cs", "class T {}");
        Put(".gitignore", "play-out/\nsrc/ignored.txt\n");
        Put("src/ignored.txt", "ignored");
        foreach (
            var args in new[]
            {
                new[] { "init", "-q", "--template=" },
                ["add", "-A"],
                ["-c", "user.name=t", "-c", "user.email=t@t", "commit", "-q", "-m", "init"],
            }
        )
        {
            var info = new ProcessStartInfo("git") { WorkingDirectory = repo };
            foreach (var arg in args)
            {
                info.ArgumentList.Add(arg);
            }

            using var process = Process.Start(info)!;
            process.WaitForExit();
            process.ExitCode.Should().Be(0, because: $"git {args[^1]} failed in the fixture");
        }
    }

    [ClassCleanup]
    public static void DeleteFixture() => Directory.Delete(_templateRoot, true);

    [TestInitialize]
    [UnsupportedOSPlatform("windows")]
    public void Init()
    {
        _root = Path.Combine(Path.GetTempPath(), "play-run-wrapper-" + Guid.NewGuid().ToString("N"));
        _repo = Path.Combine(_root, "repo");
        _fake = Path.Combine(_root, "fake");
        Directory.CreateDirectory(_fake);
        Executable(Path.Combine(_fake, "mise"), FakeMise);
        Executable(Path.Combine(_fake, "godot"), FakeGodot);
        Executable(Path.Combine(_fake, "dotnet"), FakeDotnet);
        Directory.CreateDirectory(Path.Combine(_fake, "psbin"));
        Executable(Path.Combine(_fake, "psbin", "ps"), FakePs);
        CopyTree(Path.Combine(_templateRoot, "repo"), _repo);
    }

    [TestCleanup]
    public void Cleanup() => Directory.Delete(_root, true);

    static string RepoRoot()
    {
        var dir = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(dir, "tools", "play-run.sh")))
        {
            dir = Path.GetDirectoryName(dir) ?? throw new InvalidOperationException("tools/play-run.sh not found");
        }

        return dir;
    }

    void Write(string path, string text)
    {
        var full = Path.Combine(_repo, path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, text);
    }

    string Out(string path) => Path.Combine(_repo, "play-out", path);

    int Calls => File.Exists(Path.Combine(_fake, "calls")) ? File.ReadAllLines(Path.Combine(_fake, "calls")).Length : 0;

    string[] Order => File.Exists(Path.Combine(_fake, "order")) ? File.ReadAllLines(Path.Combine(_fake, "order")) : [];

    string[] LogLines => File.Exists(Out("runs.log")) ? File.ReadAllLines(Out("runs.log")) : [];

    static readonly string[] Args = ["demo", "--seed", "abc", "--size", "2", "--fps", "10"];

    // A started process whose output is collected as it arrives, so a test can poll for a line while it runs. Disposing
    // kills a process still alive, so a failing wait leaves none behind.
    sealed class Running : IDisposable
    {
        readonly Process _process;
        readonly string _name;
        readonly StringBuilder _stdout = new();
        readonly StringBuilder _stderr = new();

        public Running(Process process, string name)
        {
            _process = process;
            _name = name;
            process.OutputDataReceived += (_, e) => Append(_stdout, e.Data);
            process.ErrorDataReceived += (_, e) => Append(_stderr, e.Data);
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
        }

        public int Pid => _process.Id;

        public string Stderr
        {
            get
            {
                lock (_stderr)
                {
                    return _stderr.ToString();
                }
            }
        }

        static void Append(StringBuilder to, string? line)
        {
            lock (to)
            {
                to.AppendLine(line);
            }
        }

        public (int Status, string Stdout, string Stderr) Finish()
        {
            if (!_process.WaitForExit(30000))
            {
                Assert.Fail($"{_name} did not exit within 30 s");
            }

            _process.WaitForExit();
            return (_process.ExitCode, _stdout.ToString(), Stderr);
        }

        public void Dispose()
        {
            if (!_process.HasExited)
            {
                _process.Kill(true);
                _process.WaitForExit();
            }

            _process.Dispose();
        }
    }

    static void WaitFor(Func<bool> condition, string what) =>
        SpinWait
            .SpinUntil(condition, TimeSpan.FromSeconds(30))
            .Should()
            .BeTrue(because: $"timed out after 30 s waiting for {what}");

    Running Start(string[] args, Dictionary<string, string?>? env = null, string? content = "content/basic")
    {
        var info = new ProcessStartInfo("sh")
        {
            WorkingDirectory = _repo,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        info.ArgumentList.Add("tools/play-run.sh");
        foreach (var arg in args)
        {
            info.ArgumentList.Add(arg);
        }

        if (content is not null && !args.Contains("--content"))
        {
            info.ArgumentList.Add("--content");
            info.ArgumentList.Add(content);
        }

        info.Environment["PLAY_RUN_MISE"] = Path.Combine(_fake, "mise");
        info.Environment["PLAY_RUN_GODOT"] = Path.Combine(_fake, "godot");
        info.Environment["PLAY_RUN_DOTNET"] = Path.Combine(_fake, "dotnet");
        // The wrapper reads no SIEDLER_DIR; an install path here shows it changes nothing.
        info.Environment["SIEDLER_DIR"] = Siedler;
        info.Environment["FAKE_DIR"] = _fake;
        foreach (var (key, value) in env ?? [])
        {
            if (value is null)
            {
                info.Environment.Remove(key);
            }
            else
            {
                info.Environment[key] = value;
            }
        }

        return new Running(Process.Start(info)!, "sh");
    }

    (int Status, string Stdout, string Stderr) Run(
        string[] args,
        Dictionary<string, string?>? env = null,
        string? content = "content/basic"
    )
    {
        using var running = Start(args, env, content);
        return running.Finish();
    }

    // The physical absolute path of the folder at path, relative to the fixture repository: the path the wrapper passes.
    string Physical(string path)
    {
        using var sh = Process.Start(
            new ProcessStartInfo("sh", ["-c", "cd \"$1\" && pwd -P", "sh", path])
            {
                WorkingDirectory = _repo,
                RedirectStandardOutput = true,
            }
        )!;
        var physical = sh.StandardOutput.ReadToEnd().Trim();
        sh.WaitForExit();
        sh.ExitCode.Should().Be(0, because: $"no folder {path}");

        return physical;
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(1)]
    public void SecondCallOnUnchangedInputsReusesTheStoredResult(int status)
    {
        var env = new Dictionary<string, string?> { ["FAKE_STATUS"] = status.ToString() };
        Run(Args, env).Status.Should().Be(status);
        File.WriteAllText(Out("demo/stray.txt"), "stray");
        File.Delete(Out("demo/end.txt"));

        var (second, stdout, _) = Run(Args, env);

        Calls.Should().Be(1);
        second.Should().Be(status);
        stdout.Should().Contain("reused");
        stdout.Should().MatchRegex(new Regex($@"reused \S+ exit {status}\b"));
        stdout.Should().Contain("WARN: a warning");
        stdout.Should().Contain("ERROR: an error");
        stdout.Contains("plain output").Should().BeFalse();
        File.ReadAllText(Out("demo/end.txt")).Should().Be("state 1\n");
        File.Exists(Out("demo/start.png")).Should().BeTrue();
        File.Exists(Out("demo/frame.wav")).Should().BeTrue();
        File.Exists(Out("demo/stray.txt")).Should().BeFalse();
    }

    // One run sequence on one repository: each step changes one input against the state the step before it ran
    // on, so an input the hash misses leaves that step on the previous entry and Godot is not started.
    [TestMethod]
    public void EachChangedHashedInputStartsGodotAgain()
    {
        var args = new List<string>([.. Args, "--content", "content/basic"]);
        var env = new Dictionary<string, string?>();
        // A content folder outside the hashed folders: only its path tells it apart.
        Write("alt/content.json", "{}");
        var steps = new (string Input, Action Change)[]
        {
            ("src", () => Write("src/Game.cs", "class Game { int x; }")),
            ("untracked-scenes", () => Write("scenes/new.tscn", "[scene]")),
            ("deleted", () => File.Delete(Path.Combine(_repo, "scenes/main.tscn"))),
            ("renamed", () => File.Move(Path.Combine(_repo, "src/Game.cs"), Path.Combine(_repo, "src/Game2.cs"))),
            ("project", () => Write("project.godot", "config 2")),
            ("csproj", () => Write("OpenSettlers.csproj", "<Project><!-- 2 --></Project>")),
            ("global-json", () => Write("global.json", "{ }")),
            ("build-props", () => Write("Directory.Build.props", "<Project><!-- 2 --></Project>")),
            ("script", () => Write("play/demo.play", "wait 2")),
            ("seed", () => args[2] = "xyz"),
            ("size", () => args[4] = "3"),
            ("no-seed", () => args.RemoveRange(1, 2)),
            ("fps", () => args[args.IndexOf("--fps") + 1] = "30"),
            ("version", () => env["FAKE_VERSION"] = "4.8.stable.mono"),
            ("content", () => args[args.IndexOf("--content") + 1] = "alt"),
        };
        Run([.. args], env);
        var expected = 1;

        foreach (var (input, change) in steps)
        {
            change();
            Run([.. args], env);
            expected++;

            Calls.Should().Be(expected, because: $"a changed {input} did not start Godot again");
        }
    }

    [TestMethod]
    public void TheOpponentsReachTheLaunchLineAndTheHash()
    {
        string[] With(params string[] opponents) => ["demo", "--game-view", "--fps", "10", .. opponents];

        Run(With("--opponents", "1:20:20:20"));
        File.ReadAllLines(Path.Combine(_fake, "args")).Should().ContainInConsecutiveOrder("--opponents", "1:20:20:20");

        Run(With("--opponents", "1:20:20:21"));
        Calls.Should().Be(2, because: "other opponents are another game");
        Run(With("--opponents", "1:20:20:20"));
        Calls.Should().Be(2, because: "the first result is stored");
        Run(With());
        Calls.Should().Be(3, because: "no opponents are another game");
        File.ReadAllLines(Path.Combine(_fake, "args")).Should().NotContain("--opponents");
    }

    // The bytes of the loaded save count, and another slot of its folder does not.
    [TestMethod]
    public void TheLoadedSaveReachesTheLaunchLineAndTheHash()
    {
        string[] args = ["demo", "--load", "3", "--saves", "my saves", "--fps", "10"];
        Write("my saves/slot-03.save", "save");

        Run(args);
        File.ReadAllLines(Path.Combine(_fake, "args"))
            .Should()
            .ContainInConsecutiveOrder("--game-view", "--load", "3", "--saves", "my saves", "--play");

        Write("my saves/slot-04.save", "another");
        Run(args);
        Calls.Should().Be(1, because: "the first result is stored");
        Write("my saves/slot-03.save", "savf");
        Run(args);
        Calls.Should().Be(2, because: "the save's bytes are an input");
        args[2] = "4";
        Run(args);
        Calls.Should().Be(3, because: "another slot is another game");
    }

    // The run empties its output folder before Godot starts, so a save in it would be gone.
    [TestMethod]
    public void ALoadFromTheRunsOwnOutputFolderExitsTwoAndKeepsTheSave()
    {
        Write("play-out/demo/saves/slot-01.save", "save");

        var result = Run(["demo", "--load", "1", "--saves", "play-out/../play-out/demo/saves", "--fps", "10"]);

        result.Status.Should().Be(2);
        result.Stderr.Should().Contain("play-out/demo, which this run empties");
        Calls.Should().Be(0);
        File.Exists(Out("demo/saves/slot-01.save")).Should().BeTrue();
    }

    // The wrapper hashes "<file> missing" for an absent project file and "<file> <git hash of the content>" for a
    // present one, so an empty file (the hash of zero bytes) and an absent file are two entries. Hand check: the
    // two lines differ in their second field, so they cannot hash alike.
    [TestMethod]
    [DataRow("project.godot")]
    [DataRow("OpenSettlers.csproj")]
    [DataRow("global.json")]
    [DataRow("Directory.Build.props")]
    public void AMissingProjectFileHashesApartFromAnEmptyOne(string file)
    {
        Run(Args);
        File.Delete(Path.Combine(_repo, file));
        Run(Args);
        Calls.Should().Be(2, because: $"a missing {file} reused the entry of the present one");

        Write(file, "");
        Run(Args);
        Calls.Should().Be(3, because: $"an empty {file} reused the entry of the missing one");

        File.Delete(Path.Combine(_repo, file));
        Run(Args);
        Calls.Should().Be(3, because: $"a missing {file} again did not reuse its own entry");
    }

    // Each signal reaches the wrapper after Godot started, which is after the wrapper wrote its pid into the lock.
    // The shell runs a trap once its foreground command ends, so the gate opens after the signal. 130 is the status
    // the trap in tools/play-run.sh states (`exit 130`).
    static void Signal(Running call, string signal)
    {
        // The shell's own kill builtin, so a host with no standalone kill executable still runs the case.
        using var kill = Process.Start("sh", ["-c", "kill -s \"$1\" \"$2\"", "sh", signal, call.Pid.ToString()])!;
        kill.WaitForExit();
        kill.ExitCode.Should().Be(0, because: $"kill -s {signal} failed");
    }

    // POSIX (the trap utility): a non-interactive shell cannot trap or reset a signal that was ignored on entry to it.
    // A test host that starts with a signal ignored, under nohup or as a background job of a shell without job
    // control, passes that ignore to every shell it starts, so the trap in tools/play-run.sh is never set for that
    // signal. The probe sets a trap for the signal and sends the signal to its own shell: status 7 means the trap
    // ran, status 0 means the signal was ignored or blocked on entry.
    const string TrapProbe = "trap \"exit 7\" \"$1\"; kill -s \"$1\" $$; exit 0";

    // The outcomes ProbeOutcome reads from status 7 and status 0 of the trap probe.
    const string Settable = "settable";
    const string Ignored = "ignored";

    // Runs PATH sh with the arguments through Process.Start, as Start runs the wrapper, and reads how it ended:
    // Settable for status 7, Ignored for status 0, and otherwise what it saw. .NET reports a process that a
    // signal ended as status 128 plus the signal number. A probe still running after the bound is killed.
    static string ProbeOutcome(TimeSpan bound, params string[] args)
    {
        using var probe = Process.Start("sh", args)!;
        if (!probe.WaitForExit(bound))
        {
            probe.Kill(true);
            probe.WaitForExit();

            return $"no exit within {bound.TotalSeconds} s";
        }

        return probe.ExitCode switch
        {
            7 => Settable,
            0 => Ignored,
            > 128 and var status => $"exit status {status}, as a probe that signal {status - 128} ended reports",
            var status => $"exit status {status}",
        };
    }

    static void InconclusiveUnlessTrappable(string signal, string outcome)
    {
        if (outcome == Settable)
        {
            return;
        }

        if (outcome == Ignored)
        {
            Assert.Inconclusive(
                $"SIG{signal} was ignored when the test host started (under nohup, say), and a non-interactive shell "
                    + "cannot trap a signal ignored on entry, so the wrapper's trap is never set"
            );
        }

        Assert.Fail($"the trap probe for SIG{signal} ended neither {Settable} nor {Ignored}: {outcome}");
    }

    // Called before Start, so an inconclusive case starts no wrapper, takes no lock, and calls no Godot.
    static void InconclusiveUnlessTrappable(string signal) =>
        InconclusiveUnlessTrappable(signal, ProbeOutcome(TimeSpan.FromSeconds(30), "-c", TrapProbe, "sh", signal));

    // A POSIX shell can add an ignore but never remove one, so on a host that itself ignores the signal the settable
    // half cannot run.
    [TestMethod]
    [DataRow("INT")]
    [DataRow("TERM")]
    [DataRow("HUP")]
    public void TheTrapProbeTellsAnIgnoredSignalFromASettableOne(string signal)
    {
        var bound = TimeSpan.FromSeconds(30);
        var underIgnoringParent = ProbeOutcome(
            bound,
            "-c",
            "trap '' \"$1\"; exec sh -c \"$2\" sh \"$1\"",
            "sh",
            signal,
            TrapProbe
        );
        underIgnoringParent.Should().Be(Ignored);

        var alone = ProbeOutcome(bound, "-c", TrapProbe, "sh", signal);
        if (alone == Ignored)
        {
            Assert.Inconclusive(
                $"the test host itself ignores SIG{signal}, and a POSIX shell cannot remove that ignore"
            );
        }

        alone.Should().Be(Settable);
    }

    [TestMethod]
    public void AnIgnoredSignalMakesTheCaseInconclusiveNamingTheSignalAndTheRule()
    {
        var inconclusive = FluentActions
            .Invoking(() => InconclusiveUnlessTrappable("HUP", Ignored))
            .Should()
            .ThrowExactly<AssertInconclusiveException>()
            .Which;

        inconclusive.Message.Should().Contain("SIGHUP");
        inconclusive.Message.Should().Contain("non-interactive shell cannot trap a signal ignored on entry");
    }

    [TestMethod]
    [DataRow("exit 3", "exit status 3")]
    [DataRow("kill -s TERM $$", "signal 15")]
    public void ATrapProbeThatEndsAnyOtherWayFailsTheCaseWithWhatItSaw(string script, string seen)
    {
        var outcome = ProbeOutcome(TimeSpan.FromSeconds(30), "-c", script);
        outcome.Should().Contain(seen);

        var failure = FluentActions
            .Invoking(() => InconclusiveUnlessTrappable("TERM", outcome))
            .Should()
            .ThrowExactly<AssertFailedException>()
            .Which;
        failure.Message.Should().Contain(outcome);
    }

    [TestMethod]
    public void ATrapProbeThatDoesNotExitWithinItsBoundIsKilledAndFailsTheCase()
    {
        var pidFile = Path.Combine(_root, "probe-pid");

        // The bound leaves a loaded host time to start sh and write the pid file before the kill.
        var outcome = ProbeOutcome(TimeSpan.FromSeconds(5), "-c", "echo $$ > \"$1\"; exec sleep 30", "sh", pidFile);

        outcome.Should().Contain("no exit within 5 s");
        File.Exists(pidFile)
            .Should()
            .BeTrue(
                because: "the probe was killed before it wrote its pid, so the test cannot check that the probe is gone"
            );
        var pid = int.Parse(File.ReadAllText(pidFile));
        FluentActions
            .Invoking(() => Process.GetProcessById(pid))
            .Should()
            .ThrowExactly<ArgumentException>(because: "the probe was left running");
        var failure = FluentActions
            .Invoking(() => InconclusiveUnlessTrappable("TERM", outcome))
            .Should()
            .ThrowExactly<AssertFailedException>()
            .Which;
        failure.Message.Should().Contain(outcome);
    }

    [TestMethod]
    [DataRow("INT")]
    [DataRow("TERM")]
    [DataRow("HUP")]
    public void ASignalReleasesTheWrappersOwnLockAndExitsOneHundredThirty(string signal)
    {
        InconclusiveUnlessTrappable(signal);
        var gate = Path.Combine(_fake, "gate");
        using var call = Start(Args, new() { ["FAKE_GATE"] = gate });
        WaitFor(() => Calls == 1, "the call to start Godot");
        File.ReadAllText(Out(".lock-demo/pid")).Should().Be(call.Pid + "\n");

        Signal(call, signal);
        File.WriteAllText(gate, "");
        var (status, _, _) = call.Finish();

        status.Should().Be(130);
        Directory.Exists(Out(".lock-demo")).Should().BeFalse(because: "the lock stayed after the signal");
        Calls.Should().Be(1);
    }

    [TestMethod]
    [DataRow("INT")]
    [DataRow("TERM")]
    [DataRow("HUP")]
    public void ASignalLeavesALockThatHoldsAnotherPid(string signal)
    {
        InconclusiveUnlessTrappable(signal);
        var gate = Path.Combine(_fake, "gate");
        using var call = Start(Args, new() { ["FAKE_GATE"] = gate });
        WaitFor(() => Calls == 1, "the call to start Godot");
        File.WriteAllText(Out(".lock-demo/pid"), "1\n");

        Signal(call, signal);
        File.WriteAllText(gate, "");
        var (status, _, _) = call.Finish();

        status.Should().Be(130);
        File.ReadAllText(Out(".lock-demo/pid")).Should().Be("1\n");
    }

    [TestMethod]
    public void AnEditOutsideTheHashedInputsReuses()
    {
        Run(Args);
        Write("README.md", "edited");
        Write("docs/T.cs", "edited");
        Write("src/ignored.txt", "edited");

        Run(Args);

        Calls.Should().Be(1);
    }

    // A test project (*.Tests) and a helper project (*.Testing, and src/Testing) is no input of a run, wherever it sits
    // under src/: adding a file to it and editing that file both reuse the stored run.
    [TestMethod]
    [DataRow("src/Domain.Tests/GameTests.cs")]
    [DataRow("src/Import/Import.Tests/ReaderTests.cs")]
    [DataRow("src/Testing/Needs.cs")]
    [DataRow("src/Domain.Testing/Fake.cs")]
    [DataRow("src/Import/Import.Testing/Fake.cs")]
    public void AnEditInATestOrHelperProjectReuses(string path)
    {
        Run(Args);
        Write(path, "added");
        Run(Args);
        Write(path, "edited");

        Run(Args);

        Calls.Should().Be(1);
    }

    [TestMethod]
    public void FreshStartsGodotOnAHitAndReplacesTheEntry()
    {
        Run(Args);

        Run([.. Args, "--fresh"], new Dictionary<string, string?> { ["FAKE_MARK"] = "2" });
        File.Delete(Out("demo/end.txt"));
        Run(Args);

        Calls.Should().Be(2);
        File.ReadAllText(Out("demo/end.txt")).Should().Be("state 2\n");
    }

    static readonly string[] Repro = [.. Args, "--repro"];

    string[] CallArgs(int call) => File.ReadAllLines(Path.Combine(_fake, $"args.{call}"));

    // Repro mode runs Godot twice, the second time alone with --minimized, leaves the visible run's output in
    // play-out/<stem>/ and the hidden run's in play-out/.repro/<stem>/hidden/, and touches no cache entry.
    [TestMethod]
    public void ReproRunsTwiceTheSecondMinimizedAndEqualOutputsMatch()
    {
        var (status, stdout, _) = Run(Repro, new Dictionary<string, string?> { ["FAKE_MARK"] = "7" });

        status.Should().Be(0, because: stdout);
        stdout.Should().Contain("repro: match");
        Calls.Should().Be(2);
        Order.Should().Equal(["dotnet build OpenSettlers.csproj", "godot", "godot"]);
        CallArgs(1).Should().NotContain("--minimized");
        CallArgs(2).Should().Equal((string[])[.. CallArgs(1), "--minimized"]);
        CallArgs(2)[Array.IndexOf(CallArgs(2), "--write-movie") + 1].Should().Be("play-out/demo/frame.png");
        File.ReadAllText(Out("demo/end.txt")).Should().Be("state 7\n");
        File.Exists(Out("demo/frame00000001.png")).Should().BeTrue();
        File.ReadAllText(Out(".repro/demo/hidden/end.txt")).Should().Be("state 7\n");
        (Directory.Exists(Out(".cache")) && Directory.EnumerateFileSystemEntries(Out(".cache")).Any())
            .Should()
            .BeFalse();
        var line = LogLines.Single().Split('\t');
        line.Length.Should().Be(13);
        line[11..].Should().Equal(["exit=0", "repro-match"]);
    }

    [TestMethod]
    public void ReproNeverReadsAStoredResult()
    {
        Run(Args);
        var entry = Directory.GetDirectories(Out(".cache")).Single();
        var before = Directory.GetFiles(entry, "*", SearchOption.AllDirectories).Select(File.ReadAllText).ToArray();

        Run(Repro).Status.Should().Be(0);
        Run([.. Repro, "--fresh"]).Status.Should().Be(0);

        Calls.Should().Be(5);
        Directory.GetDirectories(Out(".cache")).Single().Should().Be(entry);
        Directory
            .GetFiles(entry, "*", SearchOption.AllDirectories)
            .Select(File.ReadAllText)
            .ToArray()
            .Should()
            .Equal(before);
    }

    // The first difference in byte order of the file name: 42.png < end.txt < frame00000000.png < frame.wav < start.png.
    [TestMethod]
    [DataRow("frame00000001.png", "frame00000001.png")]
    [DataRow("start.png", "start.png")]
    [DataRow("end.txt", "end.txt")]
    [DataRow("start.png end.txt frame00000000.png", "end.txt")]
    [DataRow("frame.wav 42.png", "42.png")]
    public void ReproNamesTheFirstFileWhoseBytesDifferAndExitsFive(string changed, string first)
    {
        var (status, stdout, _) = Run(Repro, new Dictionary<string, string?> { ["FAKE_HIDDEN_CHANGE"] = changed });

        status.Should().Be(5, because: stdout);
        stdout.Should().Contain($"repro: {first}: the bytes differ");
        LogLines.Single().Split('\t')[11..].Should().Equal(["exit=5", "repro-differ"]);
    }

    [TestMethod]
    public void ReproNamesAFileOnlyOneRunWroteAndExitsFive()
    {
        var (status, stdout, _) = Run(Repro, new Dictionary<string, string?> { ["FAKE_HIDDEN_DROP"] = "start.png" });

        status.Should().Be(5, because: stdout);
        stdout.Should().Contain("repro: start.png: the hidden run lacks it");
    }

    [TestMethod]
    public void ReproNamesAFileOnlyTheHiddenRunWroteAndExitsFive()
    {
        var (status, stdout, _) = Run(Repro, new Dictionary<string, string?> { ["FAKE_HIDDEN_CHANGE"] = "extra.txt" });

        status.Should().Be(5, because: stdout);
        stdout.Should().Contain("repro: extra.txt: the visible run lacks it");
    }

    // Only the play driver's whole line counts; a line that merely contains its words is no never-hidden report.
    [TestMethod]
    public void ALineThatOnlyContainsTheNeverHiddenWordsStillMatches()
    {
        var env = new Dictionary<string, string?> { ["FAKE_HIDDEN_SAYS"] = "note: the window was never hidden" };

        var (status, stdout, _) = Run(Repro, env);

        status.Should().Be(0, because: stdout);
        stdout.Should().Contain("repro: match");
    }

    [TestMethod]
    [DataRow("INT")]
    [DataRow("TERM")]
    [DataRow("HUP")]
    public void ASignalDuringTheHiddenRunLeavesTheVisibleRunsOutputAndExitsOneHundredThirty(string signal)
    {
        InconclusiveUnlessTrappable(signal);
        var gate = Path.Combine(_fake, "gate");
        var env = new Dictionary<string, string?> { ["FAKE_HIDDEN_GATE"] = gate, ["FAKE_HIDDEN_CHANGE"] = "end.txt" };
        using var call = Start(Repro, env);
        WaitFor(() => Calls == 2, "the call to start the hidden run");

        Signal(call, signal);
        File.WriteAllText(gate, "");
        var (status, _, _) = call.Finish();

        status.Should().Be(130);
        File.ReadAllText(Out("demo/end.txt")).Should().Be("state 1\n");
    }

    [TestMethod]
    public void ReproReportsDifferentExitStatusesAndExitsFive()
    {
        var (status, stdout, _) = Run(Repro, new Dictionary<string, string?> { ["FAKE_HIDDEN_STATUS"] = "1" });

        status.Should().Be(5, because: stdout);
        stdout.Should().Contain("repro: the runs exit differently: visible 0, hidden 1");
    }

    [TestMethod]
    public void AHiddenRunWhoseWindowWasNeverHiddenIsNoMatch()
    {
        var (status, stdout, _) = Run(Repro, new Dictionary<string, string?> { ["FAKE_HIDDEN_DRAWN"] = "1" });

        status.Should().Be(5, because: stdout);
        stdout.Should().Contain("repro: the window was never hidden").And.Contain("unlock the screen");
        stdout.Contains("repro: match").Should().BeFalse();
        LogLines.Single().Split('\t')[11..].Should().Equal(["exit=5", "repro-never-hidden"]);
    }

    [TestMethod]
    public void ReproWithAFailedBuildRunsNothingAndExitsThree()
    {
        var (status, stdout, _) = Run(Repro, new Dictionary<string, string?> { ["FAKE_BUILD_STATUS"] = "1" });

        status.Should().Be(3);
        stdout.Should().Contain("build output");
        Calls.Should().Be(0);
        LogLines.Single().Split('\t')[11..].Should().Equal(["exit=3", "repro-build"]);
    }

    [TestMethod]
    [DataRow("4", null, 1)]
    [DataRow(null, "4", 2)]
    public void ARunExitingWithNeitherZeroNorOneEndsReproWithItsStatus(string? visible, string? hidden, int calls)
    {
        var env = new Dictionary<string, string?> { ["FAKE_STATUS"] = visible, ["FAKE_HIDDEN_STATUS"] = hidden };

        var (status, stdout, _) = Run(Repro, env);

        status.Should().Be(4, because: stdout);
        Calls.Should().Be(calls);
        stdout.Contains("repro: ").Should().BeFalse(because: stdout);
        (Directory.Exists(Out(".cache")) && Directory.EnumerateFileSystemEntries(Out(".cache")).Any())
            .Should()
            .BeFalse();
        LogLines.Single().Split('\t')[11..].Should().Equal(["exit=4", "repro-run"]);
    }

    [TestMethod]
    public void AnExitOtherThanZeroOrOneStoresNothing()
    {
        var env = new Dictionary<string, string?> { ["FAKE_STATUS"] = "4" };

        Run(Args, env).Status.Should().Be(4);
        (Directory.Exists(Out(".cache")) && Directory.EnumerateFileSystemEntries(Out(".cache")).Any())
            .Should()
            .BeFalse();
        Run(Args, env);

        Calls.Should().Be(2);
    }

    [TestMethod]
    public void ARunBuildsTheGameBeforeGodotThroughMiseAndAReuseDoesNot()
    {
        Run(Args);
        var miseCalls = File.ReadAllLines(Path.Combine(_fake, "mise.log")).Length;
        Run(Args);

        Order.Should().Equal(["dotnet build OpenSettlers.csproj", "godot"]);
        (miseCalls >= 2).Should().BeTrue();
    }

    // Each run has its own mode, layout path or seed and size, so none reuses an earlier entry and each
    // rewrites the args file. A content folder with spaces is one element of the line.
    [TestMethod]
    public void GodotGetsTheLaunchLineOfEachMode()
    {
        string[] LaunchLine()
        {
            var args = File.ReadAllLines(Path.Combine(_fake, "args"));
            return args[(Array.IndexOf(args, "--write-movie") + 2)..^2];
        }

        Write("play/a.layout", "layout");
        Write("play/b.layout", "layout");
        var basic = Physical("content/basic");

        Run(Args);
        var map = File.ReadAllLines(Path.Combine(_fake, "args"));
        var movie = Array.IndexOf(map, "--write-movie");
        map[movie + 1].Should().Be("play-out/demo/frame.png");
        map[^2..].Should().Equal(["--play", "play/demo.play"]);
        LaunchLine()
            .Should()
            .Equal(["--fixed-fps", "10", "--", "--content", basic, "--map", "--seed", "abc", "--size", "2"]);

        Run([.. Args, "--game-view"]);
        LaunchLine()
            .Should()
            .Equal(["--fixed-fps", "10", "--", "--content", basic, "--game-view", "--seed", "abc", "--size", "2"]);

        Run(["demo", "--layout", "play/a.layout", "--fps", "10"]);
        LaunchLine()
            .Should()
            .Equal(["--fixed-fps", "10", "--", "--content", basic, "--game-view", "--layout", "play/a.layout"]);

        Run(["demo", "--game-view", "--layout", "play/b.layout", "--fps", "10"]);
        LaunchLine()
            .Should()
            .Equal(["--fixed-fps", "10", "--", "--content", basic, "--game-view", "--layout", "play/b.layout"]);

        Run(["demo", "--fps", "10"]);
        var whole = File.ReadAllLines(Path.Combine(_fake, "args"));
        whole.Should().NotContain("--seed");
        whole.Should().NotContain("--size");

        Write("an install/Siedler1.exe", "");
        Run(["demo", "--fps", "10"], content: "an install");
        LaunchLine().Should().Equal(["--fixed-fps", "10", "--", "--content", Physical("an install"), "--map"]);
        Calls.Should().Be(6, because: "a run did not start Godot, so the args file is stale");
    }

    // Mode, layout path and layout bytes are hashed, a repeated call reuses, and the map and the game view
    // never share an entry.
    [TestMethod]
    public void TheModeAndTheLayoutAreHashedAndARepeatedCallReuses()
    {
        Write("play/a.layout", "layout");
        Write("play/b.layout", "layout");
        string[] a = ["demo", "--layout", "play/a.layout", "--fps", "10"];
        string[] gameView = [.. Args, "--game-view"];

        Run(Args);
        Run(gameView);
        Calls.Should().Be(2, because: "the game view reused the map view entry");
        Run(Args);
        Run(gameView);
        Calls.Should().Be(2, because: "a repeated call did not reuse");
        Directory.GetDirectories(Out(".cache")).Length.Should().Be(2);

        Run(a);
        Run(a);
        Calls.Should().Be(3, because: "a repeated layout call did not reuse");
        Run(["demo", "--layout", "play/b.layout", "--fps", "10"]);
        Calls.Should().Be(4, because: "the layout path is not hashed");
        Write("play/a.layout", "layouu");
        Run(a);
        Calls.Should().Be(5, because: "the layout bytes are not hashed");
    }

    // Every spelling of one folder resolves to its physical path: one result key, one launch path, one log field.
    [TestMethod]
    [UnsupportedOSPlatform("windows")]
    public void EverySpellingOfOneContentFolderGivesOneResult()
    {
        File.CreateSymbolicLink(Path.Combine(_repo, "link"), Path.Combine(_repo, "content", "basic"));
        var basic = Physical("content/basic");
        string[] spellings = ["content/basic", "./content/basic", "content/basic/", basic, "link"];

        foreach (var spelling in spellings)
        {
            var (status, _, stderr) = Run(Args, content: spelling);

            status.Should().Be(0, because: stderr);
            Calls.Should().Be(1, because: $"{spelling} did not reuse the result of content/basic");
        }

        var args = File.ReadAllLines(Path.Combine(_fake, "args"));
        args[Array.IndexOf(args, "--content") + 1].Should().Be(basic);
        LogLines.Select(l => l.Split('\t')[10]).Distinct().Should().Equal([$"content={basic}"]);
    }

    // The wrapper reads no SIEDLER_DIR and passes no --game: the result is the same whatever the variable holds.
    [TestMethod]
    public void TheWrapperReadsNoSiedlerDir()
    {
        Run(Args, new Dictionary<string, string?> { ["SIEDLER_DIR"] = null }).Status.Should().Be(0);
        Run(Args, new Dictionary<string, string?> { ["SIEDLER_DIR"] = "/games/other" }).Status.Should().Be(0);

        Calls.Should().Be(1, because: "a run with SIEDLER_DIR set did not reuse the result of a run with it unset");
        var args = File.ReadAllLines(Path.Combine(_fake, "args"));
        args.Should().NotContain("--game");
        args.Should().NotContain(Siedler);
    }

    // Two folders never share a result. A change to the basic set's files, a new file in it included, starts Godot
    // again.
    [TestMethod]
    public void TheContentFolderAndItsFilesAreHashed()
    {
        Write("alt/content.json", "{}");

        Run(Args);
        Run(Args, content: "alt");
        Calls.Should().Be(2, because: "a run on another folder reused the basic set's result");
        Run(Args);
        Calls.Should().Be(2, because: "a repeated basic call did not reuse");

        Write("content/basic/manifest.json", "{ }");
        Run(Args);
        Calls.Should().Be(3, because: "an edited manifest did not start Godot");
        Write("content/basic/terrain/new.png", "png");
        Run(Args);
        Calls.Should().Be(4, because: "a new image did not start Godot");
        File.Delete(Path.Combine(_repo, "content/basic/manifest.json"));
        Run(Args);
        Calls.Should().Be(5, because: "a removed manifest did not start Godot");
    }

    [TestMethod]
    public void TheLogLineNamesTheModeAndTheLayout()
    {
        Write("play/a.layout", "layout");

        Run(["demo", "--layout", "play/a.layout", "--fps", "10"]);
        Run(["demo", "--game-view", "--fps", "10"]);

        var lines = LogLines.Select(l => l.Split('\t')).ToArray();
        lines[0][5..7].Should().Equal(["mode=game-view", "layout=play/a.layout"]);
        lines[1][5..7].Should().Equal(["mode=game-view", "layout="]);
    }

    [TestMethod]
    public void AFailedBuildStartsNoGodotStoresNothingAndExitsThree()
    {
        var env = new Dictionary<string, string?> { ["FAKE_BUILD_STATUS"] = "1" };

        var (status, stdout, _) = Run(Args, env);

        status.Should().Be(3);
        stdout.Should().Contain("build output");
        Calls.Should().Be(0);
        (Directory.Exists(Out(".cache")) && Directory.EnumerateFileSystemEntries(Out(".cache")).Any())
            .Should()
            .BeFalse();
        LogLines.Single().Split('\t')[11..].Should().Equal(["exit=3", "build"]);
    }

    [TestMethod]
    public void NumberedFramesAreNotStoredAndAnAllDigitShotIs()
    {
        Run(Args);
        var entry = Directory.GetDirectories(Out(".cache")).Single();
        var stored = Directory.GetFiles(entry, "*", SearchOption.AllDirectories).Select(Path.GetFileName).ToList();

        stored.Should().Contain("42.png");
        stored.Should().NotContain("frame00000000.png");
        stored.Should().NotContain("frame00000001.png");
    }

    [TestMethod]
    public void EachCallAppendsOneLogLineWithEveryField()
    {
        Run(Args);
        Write("notes.txt", "untracked");
        Run(Args);
        Run(["demo", "--fps", "10"]);

        var lines = LogLines;
        lines.Length.Should().Be(3);
        using var git = Process.Start(
            new ProcessStartInfo("git", "rev-parse HEAD") { WorkingDirectory = _repo, RedirectStandardOutput = true }
        )!;
        var head = git.StandardOutput.ReadToEnd().Trim();
        git.WaitForExit();

        var first = lines[0].Split('\t');
        first.Length.Should().Be(13, because: lines[0]);
        first[0].Should().MatchRegex(new System.Text.RegularExpressions.Regex(@"^\d{4}-\d\d-\d\dT\d\d:\d\d:\d\dZ$"));
        first[1].Should().MatchRegex(new System.Text.RegularExpressions.Regex("^[0-9a-f]{40}$"));
        first[2..]
            .Should()
            .Equal([
                head,
                "clean",
                "demo",
                "mode=map",
                "layout=",
                "seed=abc",
                "size=2",
                "fps=10",
                $"content={Physical("content/basic")}",
                "exit=0",
                "run",
            ]);
        var second = lines[1].Split('\t');
        second[1].Should().Be(first[1]);
        (new[] { second[3], second[12] }).Should().Equal(["dirty", "reused"]);
        lines[2].Split('\t')[7..9].Should().Equal(["seed=", "size="]);
    }

    [TestMethod]
    [DataRow("no fps", "demo", "--seed", "abc")]
    [DataRow("no value", "demo", "--seed")]
    [DataRow("zero fps", "demo", "--fps", "0")]
    [DataRow("negative fps", "demo", "--fps", "-5")]
    [DataRow("text fps", "demo", "--fps", "ten")]
    [DataRow("zero size", "demo", "--size", "0", "--fps", "10")]
    [DataRow("text size", "demo", "--size", "big", "--fps", "10")]
    [DataRow("empty size", "demo", "--size", "", "--fps", "10")]
    [DataRow("empty seed", "demo", "--seed", "", "--fps", "10")]
    [DataRow("empty opponents", "demo", "--game-view", "--opponents", "", "--fps", "10")]
    [DataRow("load with no value", "demo", "--fps", "10", "--saves", "s", "--load")]
    [DataRow("text load", "demo", "--load", "one", "--saves", "s", "--fps", "10")]
    [DataRow("load without saves", "demo", "--load", "1", "--fps", "10")]
    [DataRow("load with a seed", "demo", "--load", "1", "--saves", "s", "--seed", "abc", "--fps", "10")]
    [DataRow("empty saves", "demo", "--game-view", "--saves", "", "--fps", "10")]
    [DataRow("slash stem", "play/demo", "--fps", "10")]
    [DataRow("dots stem", "..", "--fps", "10")]
    [DataRow("parent stem", "../x", "--fps", "10")]
    [DataRow("hidden stem", ".cache", "--fps", "10")]
    [DataRow("missing script", "nothing", "--fps", "10")]
    [DataRow("unknown flag", "demo", "--fps", "10", "--fast")]
    [DataRow("missing layout", "demo", "--layout", "play/none.layout", "--fps", "10")]
    [DataRow("layout with no value", "demo", "--fps", "10", "--layout")]
    [DataRow("empty layout", "demo", "--layout", "", "--fps", "10")]
    [DataRow("content with no value", "demo", "--fps", "10", "--content")]
    [DataRow("empty content", "demo", "--content", "", "--fps", "10")]
    [DataRow("repeated content", "demo", "--content", "content/basic", "--content", "content/basic", "--fps", "10")]
    [DataRow("missing content folder", "demo", "--content", "nowhere", "--fps", "10")]
    [DataRow("content is a file", "demo", "--content", "content/basic/manifest.json", "--fps", "10")]
    [DataRow("retired content-set flag", "demo", "--content-set", "basic", "--fps", "10")]
    [DataRow("retired graphics flag", "demo", "--graphics", "basic", "--fps", "10")]
    [DataRow("repeated repro", "demo", "--repro", "--fps", "10", "--repro")]
    [DataRow("timeout with no value", "demo", "--fps", "10", "--timeout")]
    [DataRow("empty timeout", "demo", "--timeout", "", "--fps", "10")]
    [DataRow("zero timeout", "demo", "--timeout", "0", "--fps", "10")]
    [DataRow("timeout not a number", "demo", "--timeout", "1m", "--fps", "10")]
    [DataRow("no args")]
    public void BadArgumentsExitTwoAndLeaveNoTrace(string reason, params string[] args) =>
        AssertUsageError(Run(args), reason);

    [TestMethod]
    [DataRow("layout with seed", "--layout", "play/a.layout", "--seed", "abc")]
    [DataRow("layout with size", "--layout", "play/a.layout", "--size", "2")]
    [DataRow("seed before layout", "--seed", "abc", "--layout", "play/a.layout")]
    [DataRow("layout with empty size", "--layout", "play/a.layout", "--size", "")]
    [DataRow("layout with empty seed", "--layout", "play/a.layout", "--seed", "")]
    public void ALayoutWithSeedOrSizeExitsTwoAndLeavesNoTrace(string reason, params string[] args)
    {
        Write("play/a.layout", "layout");
        var result = Run(["demo", .. args, "--fps", "10"]);

        AssertUsageError(result, reason);
        result
            .Stderr.Should()
            .Contain(reason.Contains("empty") ? "needs a value" : "own seed and size", because: reason);
    }

    // The gate never opens, so the fake Godot would wait 120 s: the watchdog stops it after the one second --timeout gives.
    [TestMethod]
    public void ARunThatOutlastsItsTimeoutIsStoppedExitsSixAndIsNotStored()
    {
        var gate = Path.Combine(_fake, "never");
        var watch = Stopwatch.StartNew();

        var (status, stdout, _) = Run([.. Args, "--timeout", "1"], new() { ["FAKE_GATE"] = gate });

        watch.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(20));
        status.Should().Be(6);
        stdout.Should().Contain("the run did not end within 1 s and was stopped (--timeout)");
        Calls.Should().Be(1);
        File.Exists(Out("demo/end.txt")).Should().BeFalse(because: "the stopped Godot wrote nothing after its wait");
        Directory.Exists(Out(".cache")).Should().BeFalse();
        LogLines.Should().ContainSingle().Which.Should().EndWith("\texit=6\ttimeout");
        Directory.GetFiles(Out("."), ".timeout-*").Should().BeEmpty();

        File.WriteAllText(gate, "open");
        Run(Args).Status.Should().Be(0);
        Calls.Should().Be(2, because: "a stopped run stores no result to reuse");
    }

    [TestMethod]
    public void ARunWithinItsTimeoutEndsAsBefore()
    {
        var (status, stdout, _) = Run([.. Args, "--timeout", "30"]);

        status.Should().Be(0);
        stdout.Contains("--timeout").Should().BeFalse();
        LogLines.Should().ContainSingle().Which.Should().EndWith("\texit=0\trun");
    }

    [TestMethod]
    public void AMissingContentFlagExitsTwoNamingIt()
    {
        var result = Run(Args, content: null);

        AssertUsageError(result, "no --content");
        result.Stderr.Should().Contain("--content <folder> is missing");
    }

    [TestMethod]
    public void AFailingVersionReadExitsTwo() =>
        AssertUsageError(Run(Args, new Dictionary<string, string?> { ["FAKE_VERSION_FAIL"] = "1" }), "version");

    void AssertUsageError((int Status, string Stdout, string Stderr) result, string reason)
    {
        result.Status.Should().Be(2, because: reason);
        result.Stderr.Trim().Should().NotBe("", because: reason);
        Calls.Should().Be(0, because: reason);
        Directory.Exists(Out(".cache")).Should().BeFalse(because: reason);
        LogLines.Length.Should().Be(0, because: reason);
    }

    [TestMethod]
    public void TwoConcurrentCallsForOneStemRunGodotOnceAndStoreOneEntry()
    {
        var gate = Path.Combine(_fake, "gate");
        var env = new Dictionary<string, string?> { ["FAKE_GATE"] = gate };
        using var first = Start(Args, env);
        WaitFor(() => Calls == 1, "the first call to start Godot");
        using var second = Start(Args, env);
        WaitFor(() => second.Stderr.Contains("waiting on"), "the second call to say it waits on the lock");
        File.WriteAllText(gate, "");
        var results = new[] { first.Finish(), second.Finish() };

        results.Select(r => r.Status).ToArray().Should().Equal([0, 0]);
        Calls.Should().Be(1);
        var entry = Directory.GetDirectories(Out(".cache")).Single();
        Directory.GetDirectories(entry).Select(Path.GetFileName).ToArray().Should().Equal(["out"]);
        File.ReadAllText(Out("demo/end.txt")).Should().Be("state 1\n");
    }

    [TestMethod]
    public void CallsOfDifferentStemsRunInParallel()
    {
        Write("play/other.play", "wait 1");
        var gate = Path.Combine(_fake, "gate");
        var env = new Dictionary<string, string?> { ["FAKE_GATE"] = gate };
        using var first = Start(Args, env);
        using var second = Start(["other", "--fps", "10"], env);
        // Godot of each call waits on the shut gate, so both starts show only where the calls overlap.
        WaitFor(() => Calls == 2, "both stems to start Godot while the gate is shut");
        File.WriteAllText(gate, "");

        (new[] { first.Finish().Status, second.Finish().Status }).Should().Equal([0, 0]);
    }

    void HoldLock(int pid)
    {
        Directory.CreateDirectory(Out(".lock-demo"));
        File.WriteAllText(Out(".lock-demo/pid"), pid + "\n");
    }

    [TestMethod]
    public void ALockOfADeadProcessIsTakenOver()
    {
        using var gone = Process.Start("true")!;
        gone.WaitForExit();
        HoldLock(gone.Id);

        Run(Args).Status.Should().Be(0);
        Calls.Should().Be(1);
    }

    // `ps -p abc` exits 1 with no output, so a pid that names no process reads as dead.
    [TestMethod]
    public void ALockWhosePidIsNotANumberIsTakenOver()
    {
        Directory.CreateDirectory(Out(".lock-demo"));
        File.WriteAllText(Out(".lock-demo/pid"), "abc\n");

        Run(Args).Status.Should().Be(0);
        Calls.Should().Be(1);
    }

    [TestMethod]
    [UnsupportedOSPlatform("windows")]
    public void AnUnwritablePlayOutExitsWithTwoAndLogsNoRun()
    {
        Run(Args).Status.Should().Be(0);
        var before = LogLines;
        var playOut = Path.Combine(_repo, "play-out");
        var mode = File.GetUnixFileMode(playOut);
        File.SetUnixFileMode(playOut, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        try
        {
            try
            {
                File.WriteAllText(Path.Combine(playOut, "probe"), "x");
                Assert.Inconclusive("play-out/ stays writable for this user (root)");
            }
            catch (UnauthorizedAccessException) { }

            var (status, _, stderr) = Run(Args);

            status.Should().Be(2);
            stderr.Should().Contain("play-run.sh: cannot write play-out/");
            LogLines.Should().Equal(before);
            Calls.Should().Be(1);
        }
        finally
        {
            File.SetUnixFileMode(playOut, mode);
        }
    }

    [TestMethod]
    public void ALockWithNoPidOlderThanTheGraceIsTakenOver()
    {
        Directory.CreateDirectory(Out(".lock-demo"));
        Directory.SetLastWriteTimeUtc(Out(".lock-demo"), DateTime.UtcNow.AddMinutes(-5));

        Run(Args).Status.Should().Be(0);
        Calls.Should().Be(1);
    }

    [TestMethod]
    public void ACallWaitingOnALiveLockSaysSoAndHashesTheInputsOnceItIsFree()
    {
        const string Waiting =
            "play-run.sh: waiting on play-out/.lock-demo or play-out/.lock-demo.takeover (remove them if no run is live)";
        Run(Args);
        HoldLock(Environment.ProcessId);
        using var call = Start(Args);
        WaitFor(() => call.Stderr.Contains(Waiting), "the call to say it waits on the lock");
        Write("src/Game.cs", "class Game { int changed; }");
        Directory.Delete(Out(".lock-demo"), true);
        var (status, _, stderr) = call.Finish();

        status.Should().Be(0);
        stderr.Should().Contain(Waiting);
        Calls.Should().Be(2, because: "the hash was taken before the lock, so the call reused the stale entry");
    }

    void HoldTakeover(TimeSpan age)
    {
        Directory.CreateDirectory(Out(".lock-demo.takeover"));
        Directory.SetLastWriteTimeUtc(Out(".lock-demo.takeover"), DateTime.UtcNow - age);
    }

    static int DeadPid()
    {
        using var gone = Process.Start("true")!;
        gone.WaitForExit();
        return gone.Id;
    }

    [TestMethod]
    public void ATakeoverMutexOlderThanFiveSecondsIsClearedAndTheCallGoesOn()
    {
        HoldLock(DeadPid());
        HoldTakeover(TimeSpan.FromMinutes(5));

        Run(Args).Status.Should().Be(0);
        Calls.Should().Be(1);
        Directory.Exists(Out(".lock-demo.takeover")).Should().BeFalse();
    }

    [TestMethod]
    public void AFreshTakeoverMutexMakesTheCallWaitAndTheMessageNamesIt()
    {
        HoldLock(DeadPid());
        HoldTakeover(TimeSpan.Zero);
        using var call = Start(Args);
        WaitFor(() => call.Stderr.Contains("play-out/.lock-demo.takeover"), "the call to name the takeover mutex");
        Calls.Should().Be(0);
        Directory.Delete(Out(".lock-demo.takeover"));

        call.Finish().Status.Should().Be(0);
        Calls.Should().Be(1);
    }

    // A `ps` that prints a live pid and exits 0, and judges the dead owner's pid dead (empty output, exit 1) and
    // numbers those judgments. At judgment FAKE_PS_SWAP_AT it also replaces the lock's pid with a live owner's, as
    // another call does between this call's judgment and its removal of the lock. Asked about FAKE_PS_MDEAD it
    // replaces the takeover mutex's pid with a live holder's, as a call does that takes the mutex between another
    // call's judgment of the mutex and the clearing of it, and with FAKE_PS_MLOG it appends to ps-mutex-log whether
    // the mutex path stands. FAKE_PS_OWN makes the first self-probe (a pid that is neither dead nor FAKE_PS_MDEAD)
    // leave a mutex holding that pid, which the wrapper's own pid is, as a dead earlier call with a reused pid leaves one.
    // Asked about a live pid while the lock path is free, it creates a lock for FAKE_PS_W, as a waiting call does.
    const string FakePs = """
        #!/bin/sh
        [ -n "${FAKE_PS_EXIT:-}" ] && exit "$FAKE_PS_EXIT"
        if [ "$2" = "${FAKE_PS_MSWAP_PID:-x}" ]; then
          if [ -d play-out/.lock-demo.takeover ]; then echo present; else echo absent; fi >> "$FAKE_DIR/ps-swapped-log"
          exit 1
        fi
        if [ "$2" = "${FAKE_PS_MDEAD:-x}" ]; then
          if [ -n "${FAKE_PS_MLOG:-}" ]; then
            if [ -d play-out/.lock-demo.takeover ]; then echo present; else echo absent; fi >> "$FAKE_DIR/ps-mutex-log"
          fi
          [ -n "${FAKE_PS_MSWAP:-}" ] && echo "${FAKE_PS_MSWAP_PID:-$FAKE_PS_LIVE}" > play-out/.lock-demo.takeover/pid
          exit 1
        fi
        if [ -n "${FAKE_PS_OWN:-}" ] && [ "$2" != "$FAKE_PS_DEAD" ] && [ ! -e "$FAKE_DIR/own-done" ] && [ ! -d play-out/.lock-demo.takeover ]; then
          : > "$FAKE_DIR/own-done"
          mkdir play-out/.lock-demo.takeover
          echo "$2" > play-out/.lock-demo.takeover/pid
        fi
        if [ "$2" = "$FAKE_PS_DEAD" ]; then
          n=$(cat "$FAKE_DIR/ps-count" 2>/dev/null || echo 0)
          n=$((n + 1))
          echo "$n" > "$FAKE_DIR/ps-count"
          [ "$n" = "${FAKE_PS_SWAP_AT:-0}" ] && echo "$FAKE_PS_LIVE" > play-out/.lock-demo/pid
          exit 1
        fi
        if [ -n "${FAKE_PS_W:-}" ] && [ ! -d play-out/.lock-demo ]; then
          mkdir play-out/.lock-demo
          echo "$FAKE_PS_W" > play-out/.lock-demo/pid
        fi
        echo "$2"
        exit 0
        """;

    Dictionary<string, string?> FakePsEnv(int dead, Dictionary<string, string?>? more = null)
    {
        var bin = Path.Combine(_fake, "psbin");
        var env = new Dictionary<string, string?>
        {
            ["PATH"] = bin + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH"),
            ["FAKE_PS_DEAD"] = dead.ToString(),
            ["FAKE_PS_LIVE"] = Environment.ProcessId.ToString(),
        };
        foreach (var (key, value) in more ?? [])
        {
            env[key] = value;
        }

        return env;
    }

    // The call judges the dead lock stale outside the mutex (judgment 1), clears the stale mutex, then judges it again
    // holding the mutex (judgment 3), and between that judgment and its removal the lock turns into a live owner's.
    [TestMethod]
    public void ALockThatTurnsLiveAfterTheJudgmentUnderTheMutexIsLeftInPlace()
    {
        var dead = DeadPid();
        HoldLock(dead);
        HoldTakeover(TimeSpan.FromMinutes(5));
        using var call = Start(Args, FakePsEnv(dead, new() { ["FAKE_PS_SWAP_AT"] = "3" }));
        WaitFor(() => call.Stderr.Contains("waiting on"), "the call to wait on the live owner");

        Directory
            .Exists(Out(".lock-demo.takeover"))
            .Should()
            .BeFalse(because: "the stale mutex was cleared, so the call took the branch");
        File.ReadAllText(Out(".lock-demo/pid")).Should().Be(Environment.ProcessId + "\n");
        Calls.Should().Be(0);
    }

    // Same turn, and a waiting call creates the lock path should the wrapper ever move the live lock off it: the
    // wrapper must leave exactly that one pid file in the lock, with nothing nested into it.
    [TestMethod]
    public void AJudgedLockIsNeverMovedOffItsPath()
    {
        var dead = DeadPid();
        HoldLock(dead);
        HoldTakeover(TimeSpan.FromMinutes(5));
        using var call = Start(Args, FakePsEnv(dead, new() { ["FAKE_PS_SWAP_AT"] = "3", ["FAKE_PS_W"] = "1" }));
        WaitFor(() => call.Stderr.Contains("waiting on"), "the call to wait");

        Directory.GetFileSystemEntries(Out(".lock-demo")).Select(Path.GetFileName).ToArray().Should().Equal(["pid"]);
        Calls.Should().Be(0);
    }

    [TestMethod]
    public void AFailingPsIsNoProofThatAnOwnerIsDead()
    {
        HoldLock(Environment.ProcessId);
        using var call = Start(Args, FakePsEnv(DeadPid(), new() { ["FAKE_PS_EXIT"] = "127" }));
        WaitFor(() => call.Stderr.Contains("waiting on"), "the call to wait when ps fails");

        File.ReadAllText(Out(".lock-demo/pid")).Should().Be(Environment.ProcessId + "\n");
        Calls.Should().Be(0);
    }

    // A `ps` without -p (BusyBox) prints its usage and exits 1, which is no proof that the owner is dead.
    [TestMethod]
    public void APsThatRejectsItsArgumentsWithExitOneIsNoProofThatAnOwnerIsDead()
    {
        HoldLock(Environment.ProcessId);
        using var call = Start(Args, FakePsEnv(DeadPid(), new() { ["FAKE_PS_EXIT"] = "1" }));
        WaitFor(() => call.Stderr.Contains("waiting on"), "the call to wait when ps rejects -p");

        File.ReadAllText(Out(".lock-demo/pid")).Should().Be(Environment.ProcessId + "\n");
        Calls.Should().Be(0);
    }

    void HoldTakeover(int holder, TimeSpan age)
    {
        HoldTakeover(age);
        File.WriteAllText(Out(".lock-demo.takeover/pid"), holder + "\n");
        Directory.SetLastWriteTimeUtc(Out(".lock-demo.takeover"), DateTime.UtcNow - age);
    }

    [TestMethod]
    public void AFreshTakeoverMutexOfADeadHolderIsClearedAndTheCallGoesOn()
    {
        HoldLock(DeadPid());
        HoldTakeover(DeadPid(), TimeSpan.Zero);

        Run(Args).Status.Should().Be(0);
        Calls.Should().Be(1);
        Directory.Exists(Out(".lock-demo.takeover")).Should().BeFalse();
    }

    [TestMethod]
    public void AnOldTakeoverMutexOfALiveHolderMakesTheCallWait()
    {
        HoldLock(DeadPid());
        HoldTakeover(Environment.ProcessId, TimeSpan.FromMinutes(5));
        using var call = Start(Args);
        WaitFor(
            () => call.Stderr.Contains("play-out/.lock-demo.takeover"),
            "the call to wait on the live holder's mutex"
        );

        File.ReadAllText(Out(".lock-demo.takeover/pid")).Should().Be(Environment.ProcessId + "\n");
        Calls.Should().Be(0);
    }

    // The call judges the mutex of a dead holder stale, and before it clears the mutex a live call takes the path
    // (the fake ps puts a live pid into the mutex). The call must leave that holder's mutex in place and wait.
    [TestMethod]
    public void AMutexThatTurnsLiveBeforeItIsClearedIsLeftInPlaceAndTheCallWaits()
    {
        var deadHolder = DeadPid();
        var deadOwner = DeadPid();
        HoldLock(deadOwner);
        HoldTakeover(deadHolder, TimeSpan.FromMinutes(5));
        using var call = Start(
            Args,
            FakePsEnv(deadOwner, new() { ["FAKE_PS_MDEAD"] = deadHolder.ToString(), ["FAKE_PS_MSWAP"] = "1" })
        );
        WaitFor(() => call.Stderr.Contains("waiting on"), "the call to wait on the live holder's mutex");

        File.ReadAllText(Out(".lock-demo.takeover/pid")).Should().Be(Environment.ProcessId + "\n");
        Directory
            .GetFileSystemEntries(Out(""), ".lock-demo.takeover*")
            .Length.Should()
            .Be(1, because: "no sibling of the mutex is left");
        Calls.Should().Be(0);
    }

    // The reaper of dead holder D judges the mutex stale a second time, and by then another dead holder E has taken
    // the path (the fake ps puts E's pid into the mutex). D's reaper must leave E's mutex in place: the call goes on
    // through E's reaper, which judges the mutex stale (ps-swapped-log) before it clears it.
    [TestMethod]
    public void AReaperOfOneDeadHolderLeavesTheMutexOfAnotherDeadHolderToItsOwnReaper()
    {
        var holderD = DeadPid();
        var holderE = DeadPid();
        var deadOwner = DeadPid();
        HoldLock(deadOwner);
        HoldTakeover(holderD, TimeSpan.Zero);
        var call = Run(
            Args,
            FakePsEnv(
                deadOwner,
                new()
                {
                    ["FAKE_PS_MDEAD"] = holderD.ToString(),
                    ["FAKE_PS_MSWAP"] = "1",
                    ["FAKE_PS_MSWAP_PID"] = holderE.ToString(),
                }
            )
        );

        call.Status.Should().Be(0);
        Calls.Should().Be(1);
        var log = File.ReadAllLines(Path.Combine(_fake, "ps-swapped-log"));
        (log.Length >= 3 && log.All(l => l == "present"))
            .Should()
            .BeTrue(
                because: "E's mutex stood through D's reaper and was judged again by E's reaper: "
                    + string.Join(",", log)
            );
        Directory.GetFileSystemEntries(Out(""), ".lock-demo.takeover*").Length.Should().Be(0);
    }

    // The mutex is never moved off its path: while the call judges it stale a second time, the path still stands, so
    // no third call can take it and no live holder's mutex can be dropped when it is put back.
    [TestMethod]
    public void AStaleMutexStandsOnItsPathWhileItIsJudgedAgain()
    {
        var deadHolder = DeadPid();
        var deadOwner = DeadPid();
        HoldLock(deadOwner);
        HoldTakeover(deadHolder, TimeSpan.Zero);
        var call = Run(
            Args,
            FakePsEnv(deadOwner, new() { ["FAKE_PS_MDEAD"] = deadHolder.ToString(), ["FAKE_PS_MLOG"] = "1" })
        );

        call.Status.Should().Be(0);
        var log = File.ReadAllLines(Path.Combine(_fake, "ps-mutex-log"));
        (log.Length >= 2).Should().BeTrue(because: "the mutex is judged before and while it is cleared");
        log.All(l => l == "present")
            .Should()
            .BeTrue(because: "the mutex path stood at every judgment: " + string.Join(",", log));
    }

    // A call never waits on a mutex that holds its own pid outside its critical section (pid reuse: a dead
    // earlier call with this call's pid left it there): it removes it and goes on.
    [TestMethod]
    public void AMutexHoldingTheCallsOwnPidOutsideItsCriticalSectionIsRemovedAndTheCallGoesOn()
    {
        var dead = DeadPid();
        HoldLock(dead);
        var call = Run(Args, FakePsEnv(dead, new() { ["FAKE_PS_OWN"] = "1" }));

        call.Status.Should().Be(0);
        Calls.Should().Be(1);
        Directory.Exists(Out(".lock-demo.takeover")).Should().BeFalse();
    }

    void HoldReap(string key, string? pid, TimeSpan age)
    {
        Directory.CreateDirectory(Out($".lock-demo.takeover.reap.{key}"));
        if (pid is not null)
        {
            File.WriteAllText(Out($".lock-demo.takeover.reap.{key}/pid"), pid + "\n");
        }

        Directory.SetLastWriteTimeUtc(Out($".lock-demo.takeover.reap.{key}"), DateTime.UtcNow - age);
    }

    // One reaper per dead holder: while a live call is reaping the mutex of holder D, another call leaves it.
    [TestMethod]
    public void ALiveReaperOfTheHoldersMutexMakesTheCallWait()
    {
        var deadHolder = DeadPid();
        HoldLock(DeadPid());
        HoldTakeover(deadHolder, TimeSpan.Zero);
        HoldReap(deadHolder.ToString(), Environment.ProcessId.ToString(), TimeSpan.FromMinutes(5));
        using var call = Start(Args);
        WaitFor(() => call.Stderr.Contains("waiting on"), "the call to wait on the reaper");

        Directory.Exists(Out(".lock-demo.takeover")).Should().BeTrue(because: "the mutex is left to the reaper");
        Calls.Should().Be(0);
    }

    // A reaper killed inside its step leaves a reap dir with a dead pid, or with none: both are cleared by the next
    // call, which then reaps the mutex and goes on.
    [TestMethod]
    public void AReapDirOfADeadReaperIsClearedAndTheCallGoesOn()
    {
        var deadHolder = DeadPid();
        HoldLock(DeadPid());
        HoldTakeover(deadHolder, TimeSpan.Zero);
        HoldReap(deadHolder.ToString(), DeadPid().ToString(), TimeSpan.Zero);

        Run(Args).Status.Should().Be(0);
        Calls.Should().Be(1);
        Directory.GetFileSystemEntries(Out(""), ".lock-demo.takeover*").Length.Should().Be(0);
    }

    [TestMethod]
    public void AReapDirWithNoPidOlderThanFiveSecondsIsClearedAndTheCallGoesOn()
    {
        HoldLock(DeadPid());
        HoldTakeover(TimeSpan.FromMinutes(5));
        HoldReap("nopid", null, TimeSpan.FromMinutes(5));

        Run(Args).Status.Should().Be(0);
        Calls.Should().Be(1);
        Directory.GetFileSystemEntries(Out(""), ".lock-demo.takeover*").Length.Should().Be(0);
    }

    // Two calls find a dead lock beside a stale mutex. The lock is taken over once: one Godot call, one stored entry.
    [TestMethod]
    public void TwoCallsOnADeadLockAndAStaleMutexRunGodotOnceAndStoreOneEntry()
    {
        HoldLock(DeadPid());
        HoldTakeover(TimeSpan.FromMinutes(5));
        using var first = Start(Args);
        using var second = Start(Args);
        var results = new[] { first.Finish(), second.Finish() };

        results.Select(r => r.Status).ToArray().Should().Equal([0, 0]);
        Calls.Should().Be(1);
        Directory.GetDirectories(Out(".cache")).Length.Should().Be(1);
    }

    // kill -0 on pid 1 fails with EPERM for a user other than root, which a liveness check by kill -0 reads as dead.
    [TestMethod]
    public void ALockHeldByAnotherUsersLiveProcessMakesTheCallWait()
    {
        HoldLock(1);
        using var call = Start(Args);
        WaitFor(() => call.Stderr.Contains("waiting on"), "the call to wait on pid 1's lock");

        File.ReadAllText(Out(".lock-demo/pid")).Should().Be("1\n");
        Calls.Should().Be(0);
    }
}
