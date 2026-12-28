# Changelog

All notable changes to **Tamp.Playwright.V1** are documented here.

The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

## [Unreleased]

## [0.2.1] - 2026-12-28 - every reporter runs, not only the last

### Fixed

- **Only the last `AddReporter` took effect** (#20). `Test` and `MergeReports` emitted one `--reporter` per name, and Playwright keeps only the last of a repeated flag, without a warning. They now emit one comma-separated value: `--reporter blob,junit`.

  You were affected if you added more than one reporter to either verb. The README's own sharded example was: `blob` + `junit` wrote no blob report, so there was nothing to merge, and `html` + `junit` wrote no HTML report. After upgrading, output that was missing appears; nothing needs to change in your build script. If you had worked around it with `AddReporter("blob,junit")`, that still works.

- **Only the last `AddBrowser` on `Test` took effect** (#22). Same cause: `AddBrowser("chromium").AddBrowser("firefox")` ran the suite in Firefox only and reported success. `--browser` has no list form, so chromium + firefox + webkit is now emitted as `--browser all`, and any other mix of different browsers throws `InvalidOperationException` when the plan is built.

  If you get that exception after upgrading, your build was testing only the last browser. Define projects in `playwright.config` and select them with `AddProject`, or use `AddBrowser("all")`. `Install` and `InstallDeps` take browsers as plain arguments and were not affected.

## [0.2.0] - 2026-11-20 - .NET 11 in, .NET 8 and .NET 9 out

### Changed

- **Multi-targets `net10.0;net11.0`** instead of `net8.0;net9.0;net10.0` ([ADR 0015](https://github.com/tamp-build/tamp/blob/main/docs/adr/0015-target-framework-strategy.md)). .NET 11 shipped 2026-11-10 and .NET 8 and .NET 9 reached end of support the same day; the rule is to add a TFM the day a release ships and drop one the day Microsoft ends its support. `global.json` pins SDK 11.0.100.

  **If you target `net8.0` or `net9.0`, stay on the previous version** — this one carries no assets your project can resolve.

- **`Tamp.*` pinned to 1.21.0**, which carries a SARIF fix worth knowing about if this project's output is read as evidence: before 1.21.0, a SARIF result whose scanner omitted `level` was read as `none` — the least severe value — instead of the declared `warning`, on every runtime before net11 ([tamp#166](https://github.com/tamp-build/tamp/issues/166)).

- **Publishing moved to nuget.org trusted publishing (OIDC).** The `tamp_nuget_api_key` org secret expired 2026-11-01 along with every other pre-2026-08-17 nuget.org key. The publish job now mints a short-lived key from its own OIDC token, so there is no long-lived credential to rotate or leak.

## [0.1.2] — 2026-09-27

### Added

- Package now ships XML documentation files (`.xml`) alongside the assembly, so consumers get IntelliSense and API docs. (Mirrors [tamp-build/tamp#3](https://github.com/tamp-build/tamp/pull/50).)


## [0.1.1] - 2026-05-11

### Added
- Object-init overloads on every Playwright wrapper (TAM-161 satellite fanout).

## [0.1.0]

- Initial release.
