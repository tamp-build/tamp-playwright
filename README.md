# Tamp.Playwright

Playwright CLI wrapper for [Tamp](https://github.com/tamp-build/tamp).

| Package | Playwright | Status |
|---|---|---|
| [`Tamp.Playwright.V1`](src/Tamp.Playwright.V1) | 1.x | preview |

Requires `Tamp.Core ≥ 1.0.3`.

Checked against Playwright 1.37.0, 1.49.1 and 1.66.1. Some verbs and flags need a newer Playwright than
1.37.0, which has no `ClearCache`, no `--only-changed` and no `--no-shell` / `--only-shell`. `MergeReports`
does not exist in Playwright 1.12.

## Why a separate repo

Playwright ships fast — new minor every 4–6 weeks. The satellite-repo
pattern lets the wrapper track Playwright independently of `tamp` core.

## Install

```xml
<PackageVersion Include="Tamp.Playwright.V1" Version="0.1.0" />
```

```xml
<PackageReference Include="Tamp.Playwright.V1" />
```

## Verbs

| Verb | Notes |
|---|---|
| `Test` | The canonical CI verb. Browsers, projects, sharding (`SetShard(1, 4)`), reporters, retries, traces, snapshots, UI mode. |
| `Install` | Browser install. `--with-deps`, `--dry-run`, `--force`, `--no-shell` / `--only-shell`. |
| `InstallDeps` | OS-level deps only (Linux). |
| `Uninstall` | Remove browsers. `--all`. |
| `Codegen` | Recorder UI. `--target`, `--browser`, `--output`, `--device`, `--viewport-size`. |
| `ShowReport` | Open HTML report. |
| `MergeReports` | Stitch sharded blob reports. |
| `ClearCache` | Wipe browser/asset cache. |
| `Open` | Inspector against URL. |
| `Raw` | Escape hatch. |

### Several reporters, several browsers

`AddReporter` can be called more than once, on `Test` and on `MergeReports`. The names go out as one
comma-separated value (`--reporter blob,junit`), which is the form
[Playwright documents](https://playwright.dev/docs/test-cli); it keeps only the last of a repeated flag.

`--browser` takes one value: `chromium`, `firefox`, `webkit` or `all`. `AddBrowser` for all three is sent as
`all`. Two different browsers cannot be expressed on the command line, so that throws; define projects in
`playwright.config` and select them with `AddProject`.

## Quick example — sharded CI run

```csharp
using Tamp;
using Tamp.Playwright.V1;

[NuGetPackage("playwright", UseSystemPath = true)]
readonly Tool PlaywrightTool = null!;

[Parameter("Shard index (1-based)")]
readonly int Shard;

[Parameter("Total shards")]
readonly int TotalShards = 4;

Target InstallBrowsers => _ => _.Executes(() =>
    Playwright.Install(PlaywrightTool, s => s
        .AddBrowser("chromium")
        .SetWithDeps()
        .SetWorkingDirectory(RootDirectory / "frontend")));

Target E2E => _ => _
    .DependsOn(nameof(InstallBrowsers))
    .Executes(() =>
        Playwright.Test(PlaywrightTool, s => s
            .SetForbidOnly()
            .SetShard(Shard, TotalShards)
            .AddReporter("blob")
            .AddReporter("junit")
            .SetTrace("on-first-retry")
            .SetRetries(2)
            .SetWorkers(4)
            .SetWorkingDirectory(RootDirectory / "frontend")));

Target MergeShards => _ => _.Executes(() =>
    Playwright.MergeReports(PlaywrightTool, s => s
        .AddReporter("html")
        .AddReporter("junit")
        .SetReportFolder("blob-reports")
        .SetWorkingDirectory(RootDirectory / "frontend")));
```

## Releasing

See [MAINTAINERS.md](MAINTAINERS.md).

## Settings authoring style

Examples above use the fluent `Set*`-chain shape. Every wrapper verb also accepts a `new XxxSettings { ... }` object-init form — both produce identical `CommandPlan`s. The fluent shape stays canonical in docs and the `tamp init` template; opt into object-init scaffolding via `tamp init --settings-style=init`.

See [Build Script Authoring → Two authoring styles](https://github.com/tamp-build/tamp/wiki/Build-Script-Authoring#two-authoring-styles-for-wrapper-calls-120) on the wiki for the side-by-side comparison.
