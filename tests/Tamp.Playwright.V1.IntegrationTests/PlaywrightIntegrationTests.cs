using System.IO;
using Tamp;
using Xunit;
using Xunit.Abstractions;

namespace Tamp.Playwright.V1.IntegrationTests;

/// <summary>
/// Exercises the wrapper against a real Playwright 1.x CLI. No browser is
/// installed (~300MB per OS), so nothing here opens a page: the
/// <c>test</c> runs use a spec that takes no <c>page</c> fixture, which
/// Playwright runs without a browser.
///
/// Covered:
///   - <c>test</c> and <c>merge-reports</c> with several reporters
///   - <c>test --list</c> with several browsers
///   - <c>--version</c> via Raw (proves wrapper-to-process plumbing)
///   - <c>install --dry-run</c> with single + multiple browsers
///     (proves repeated positional emission round-trips)
///   - <c>--help</c> via Raw, comparing the wrapper's argv to a
///     known-good shape of the CLI surface
/// </summary>
public sealed class PlaywrightIntegrationTests : IDisposable
{
    private readonly ITestOutputHelper _output;
    private readonly string _workdir = Path.Combine(Path.GetTempPath(), $"tamp-playwright-it-{Guid.NewGuid():N}");

    public PlaywrightIntegrationTests(ITestOutputHelper output) => _output = output;

    private static string? ResolveOnPath(string baseName)
    {
        var pathEnv = Environment.GetEnvironmentVariable("PATH") ?? "";
        var names = OperatingSystem.IsWindows()
            ? new[] { $"{baseName}.cmd", $"{baseName}.exe", $"{baseName}.bat", $"{baseName}.ps1", baseName }
            : new[] { baseName };
        foreach (var dir in pathEnv.Split(Path.PathSeparator))
        {
            if (string.IsNullOrEmpty(dir)) continue;
            foreach (var n in names)
            {
                var c = Path.Combine(dir, n);
                if (File.Exists(c)) return c;
            }
        }
        return null;
    }

    private static Tool ResolveTool() =>
        new(AbsolutePath.Create(ResolveOnPath("playwright")
            ?? throw new InvalidOperationException("playwright not found on PATH. Install: npm i -g @playwright/test@1")));

    public void Dispose()
    {
        try { if (Directory.Exists(_workdir)) Directory.Delete(_workdir, recursive: true); }
        catch (IOException) { /* a leftover temp folder is not a test failure */ }
        catch (UnauthorizedAccessException) { /* same */ }
    }

    /// <summary>The <c>@playwright/test</c> folder the resolved <c>playwright</c> belongs to: a local .bin, or a global install.</summary>
    private static string PackageOf(Tool tool)
    {
        var bin = Path.GetDirectoryName(tool.Executable.Value)!;
        string[] candidates = [Path.Combine(bin, ".."), Path.Combine(bin, "node_modules"), Path.Combine(bin, "..", "lib", "node_modules")];
        return candidates.Select(c => Path.GetFullPath(Path.Combine(c, "@playwright", "test"))).FirstOrDefault(Directory.Exists)
            ?? throw new InvalidOperationException($"@playwright/test not found next to {tool.Executable.Value}");
    }

    /// <summary>Writes a project with one spec that needs no browser. The spec loads @playwright/test by its true
    /// path: Node loads the package a second time when the letter case differs, and Playwright then refuses the spec.</summary>
    private Dictionary<string, string> StageProject(Tool tool)
    {
        Directory.CreateDirectory(_workdir);
        File.WriteAllText(Path.Combine(_workdir, "playwright.config.js"), "module.exports = { testDir: '.' };\n");
        File.WriteAllText(Path.Combine(_workdir, "sum.spec.js"), """
            const { test, expect } = require(require('fs').realpathSync.native(process.env.PLAYWRIGHT_TEST_PACKAGE));
            test('adds', () => { expect(1 + 1).toBe(2); });
            """);
        return new Dictionary<string, string>
        {
            ["PLAYWRIGHT_TEST_PACKAGE"] = PackageOf(tool),
            ["PLAYWRIGHT_JUNIT_OUTPUT_NAME"] = Path.Combine(_workdir, "junit.xml"),
            ["PLAYWRIGHT_HTML_REPORT"] = Path.Combine(_workdir, "html"),
            ["PLAYWRIGHT_HTML_OPEN"] = "never",
        };
    }

    [Fact]
    public void Sharded_Run_And_Merge_Write_Every_Reporters_Output()
    {
        // The README's E2E + MergeShards example. With a repeated --reporter only junit.xml appeared.
        var tool = ResolveTool();
        var env = StageProject(tool);
        var junit = Path.Combine(_workdir, "junit.xml");
        var blobs = Path.Combine(_workdir, "blob-report");

        var test = new PlaywrightTestSettings { WorkingDirectory = _workdir, Reporters = { "blob", "junit" } };
        foreach (var (key, value) in env) test.SetEnv(key, value);
        Assert.Equal(0, Run(Playwright.Test(tool, test)).ExitCode);
        Assert.True(File.Exists(junit), "test: no junit.xml");
        Assert.True(Directory.Exists(blobs) && Directory.GetFiles(blobs, "*.zip").Length == 1, "test: no blob report");

        File.Delete(junit);
        var merge = new PlaywrightMergeReportsSettings { WorkingDirectory = _workdir, Reporters = { "html", "junit" }, ReportFolder = "blob-report" };
        foreach (var (key, value) in env) merge.SetEnv(key, value);
        Assert.Equal(0, Run(Playwright.MergeReports(tool, merge)).ExitCode);
        Assert.True(File.Exists(junit), "merge-reports: no junit.xml");
        Assert.True(File.Exists(Path.Combine(_workdir, "html", "index.html")), "merge-reports: no html report");
    }

    [Fact]
    public void All_Three_Browsers_Are_Listed()
    {
        var tool = ResolveTool();
        var env = StageProject(tool);
        var settings = new PlaywrightTestSettings { WorkingDirectory = _workdir, List = true, Browsers = { "chromium", "firefox", "webkit" } };
        foreach (var (key, value) in env) settings.SetEnv(key, value);
        var result = Run(Playwright.Test(tool, settings));
        Assert.Equal(0, result.ExitCode);
        foreach (var browser in new[] { "[chromium]", "[firefox]", "[webkit]" })
            Assert.Contains(browser, result.StdoutText);
    }

    private CaptureResult Run(CommandPlan plan)
    {
        _output.WriteLine($"$ {plan.Executable} {string.Join(' ', plan.Arguments)}");
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var result = ProcessRunner.Capture(plan);
        foreach (var line in result.Lines)
            _output.WriteLine($"  [{line.Type}] {line.Text}");
        _output.WriteLine($"  → exit {result.ExitCode} after {clock.Elapsed}");
        return result;
    }

    [Fact]
    public void Raw_Version_Reports_1_x()
    {
        var tool = ResolveTool();
        var plan = Playwright.Raw(tool, "--version");
        var result = Run(plan);
        Assert.Equal(0, result.ExitCode);
        var combined = result.StdoutText + result.StderrText;
        Assert.Matches(@"[Vv]ersion\s+1\.\d+\.\d+|1\.\d+\.\d+", combined);
    }

    [Fact]
    public void Install_DryRun_Single_Browser()
    {
        var tool = ResolveTool();
        var plan = Playwright.Install(tool, s => s.SetDryRun().AddBrowser("chromium"));
        var result = Run(plan);
        Assert.Equal(0, result.ExitCode);
        var combined = result.StdoutText + result.StderrText;
        Assert.Contains("chromium", combined, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Install_DryRun_Multiple_Browsers_Round_Trips()
    {
        // Repeated positional args at the tail — verifies the wrapper's
        // emission order is what the CLI parser expects.
        var tool = ResolveTool();
        var plan = Playwright.Install(tool, s => s
            .SetDryRun()
            .AddBrowser("chromium")
            .AddBrowser("firefox"));
        var result = Run(plan);
        Assert.Equal(0, result.ExitCode);
        var combined = result.StdoutText + result.StderrText;
        Assert.Contains("chromium", combined, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("firefox", combined, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Raw_Test_Help_Surfaces_Expected_Flags()
    {
        // `playwright test --help` prints the test verb's argument table
        // — confirms our wrapper's flag names match the CLI's. If
        // Playwright renames a flag in a future minor, this is the
        // shape that breaks first.
        var tool = ResolveTool();
        var plan = Playwright.Raw(tool, "test", "--help");
        var result = Run(plan);
        Assert.Equal(0, result.ExitCode);
        var combined = result.StdoutText + result.StderrText;
        foreach (var flag in new[] { "--config", "--browser", "--project", "--shard", "--reporter", "--retries", "--workers", "--grep", "--max-failures", "--update-snapshots" })
        {
            Assert.Contains(flag, combined);
        }
    }

    [Fact]
    public void Raw_Install_Help_Surfaces_Expected_Flags()
    {
        var tool = ResolveTool();
        var plan = Playwright.Raw(tool, "install", "--help");
        var result = Run(plan);
        Assert.Equal(0, result.ExitCode);
        var combined = result.StdoutText + result.StderrText;
        foreach (var flag in new[] { "--with-deps", "--dry-run", "--force" })
        {
            Assert.Contains(flag, combined);
        }
    }
}
