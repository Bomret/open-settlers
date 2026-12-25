using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenSettlers.Tests;

// .github/workflows/ci.yml bounds its job and keeps every run of a push to main.
[TestClass]
public sealed class CiWorkflowTests
{
    static string Workflow => File.ReadAllText(PythonTool.InRepo(".github", "workflows", "ci.yml"));

    [TestMethod]
    public void TheCheckJobEndsAfterThirtyMinutes()
    {
        TimeoutMinutes(Workflow).Should().Be("30");
    }

    [TestMethod]
    public void ACheckJobWithoutATimeoutHasNone()
    {
        var unbounded = Workflow.Replace("    timeout-minutes: 30\n", "");

        TimeoutMinutes(unbounded).Should().BeNull();
    }

    // GitHub keeps one running and one pending run per concurrency group and cancels the pending one when another
    // queues, whatever cancel-in-progress says. A pull request groups by its ref and cancels its earlier run; a push to
    // main groups by its commit, so it holds that push alone, and is never cancelled.
    [TestMethod]
    public void APullRequestCancelsItsEarlierRunAndEachPushToMainRunsAlone()
    {
        ConcurrencyDrift(Workflow).Should().BeNull();
    }

    [TestMethod]
    public void AGroupKeyedOnTheCommitAloneDrifts()
    {
        var bySha = Workflow.Replace("github.event_name == 'pull_request' && github.ref || github.sha", "github.sha");

        ConcurrencyDrift(bySha).Should().Contain("group");
    }

    [TestMethod]
    public void CancellingEveryRunInProgressDrifts()
    {
        var always = Workflow.Replace(
            "cancel-in-progress: ${{ github.event_name == 'pull_request' }}",
            "cancel-in-progress: true"
        );

        ConcurrencyDrift(always).Should().Contain("cancel-in-progress");
    }

    // A message naming the concurrency key that keys or cancels otherwise than ci.yml's comment states, or null.
    static string? ConcurrencyDrift(string workflow)
    {
        var lines = workflow.Split('\n').Select(l => l.Trim()).ToArray();
        if (
            !lines.Contains(
                "group: ${{ github.workflow }}-${{ github.event_name == 'pull_request' && github.ref || github.sha }}"
            )
        )
        {
            return "the concurrency group keys a pull request otherwise than on its ref, or a push otherwise than on its commit";
        }

        return lines.Contains("cancel-in-progress: ${{ github.event_name == 'pull_request' }}")
            ? null
            : "cancel-in-progress cancels otherwise than only a pull request's earlier run";
    }

    // The value of the workflow job's timeout-minutes: key, or null where the job carries none.
    static string? TimeoutMinutes(string workflow) =>
        Job(workflow)
            ?.Select(l => Regex.Match(l, @"^    timeout-minutes:\s*(\S+)\s*$"))
            .FirstOrDefault(m => m.Success)
            ?.Groups[1]
            .Value;

    // The body lines of the first job under jobs:, or null where ci.yml holds none.
    static string[]? Job(string workflow)
    {
        var lines = workflow.Split('\n').Select(l => l.TrimEnd('\r')).ToArray();
        var jobs = Array.IndexOf(lines, "jobs:");
        var job =
            jobs < 0
                ? null
                : lines.Skip(jobs + 1).Select(l => Regex.Match(l, @"^  ([\w-]+):\s*$")).FirstOrDefault(m => m.Success);
        if (job is null)
        {
            return null;
        }

        return
        [
            .. lines
                .SkipWhile(l => l != job.Value)
                .Skip(1)
                .TakeWhile(l => l.Length == 0 || l.StartsWith("   ", StringComparison.Ordinal)),
        ];
    }
}
