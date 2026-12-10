# Changelog

## 2.1.12

### Changed

- Updated Polly.Core to 8.9.1, and System.Threading.RateLimiting and System.IO.Pipelines to 10.0.16.

## 2.1.11

### Fixed

- Fixed a false `Graph reported 100 items but only 57 were returned` warning on Intune collections. Intune returns `@odata.count` on every page, containing the number of items read for that page before `$filter` ran. The count is now only used when requested with `$count=true`.

## 2.1.10

### Fixed

- Fixed `Connect-IPPSSession` failing when mgx was imported and Microsoft Graph was connected. Since the dependency resolver answered for every missing assembly, ExchangeOnlineManagement got the MSAL loaded by Microsoft.Graph.Authentication instead of its own. The resolver now only resolves assemblies shipped in the module's `Dependencies` folder.

## 2.1.9

### Fixed

- Fixed `Could not build auth-only HTTP client. Falling back to SDK client.` with Microsoft.Graph.Authentication 2.41 and later, which moved its authentication handler.
- A 500 is no longer retried and no longer counts toward the circuit breaker. One endpoint returning 500 on every request opened the circuit and stopped all other requests.

### Changed

- `CircuitBreakerMinThroughput` defaults to 100 instead of 40.

## 2.1.8

### Fixed

- Fixed an issue where paging would stop after three consecutive empty pages. The limit is now 1000, meaning up to 1000 consecutive empty pages are followed, and results after empty pages with a nextLink (Intune `$filter`) are returned. An empty page repeating a nextLink ends paging with a warning. Applies to `-All` and fan-out.

## 2.1.7

### Added

- `Invoke-MgxRequest -Envelope` emits the payload as the service sent it, collection envelope and all, instead of the items inside it. Without it a collection holding one item and a single entity arrive as the same thing - one object - which a caller that has to tell them apart cannot do. `-All` keeps aggregating pages and ignores the switch. Upstream does not carry this.

### Fixed

- The batch retry loop waited out its exponential fallback without regard for `MaxRetryAfterSeconds`, which caps only the delays a server asks for. Both now answer to the same ceiling.

## 2.1.6

Merges upstream `gromedev/mgx` 2.1.2 through 2.1.5. The module name, version line, target framework, CI and examples remain this fork's. The version jumps from 2.1.1 to 2.1.6 so the two version lines stop colliding: upstream had already released its own 2.1.2.

### Fixed

- A Graph error reported only its top level message, which for a validation failure is only `The request is invalid.`, while the property that was actually wrong sat in the `innerError` of the response and was discarded. `GraphServiceException` now appends that message and exposes it as `InnerErrorMessage`. Upstream does not carry this.

### From upstream

- Request bodies serialize correctly for enums, byte arrays, `TimeSpan`, `DateTime` without a `Kind`, `PSCustomObject` members and non-ASCII text, and refuse `SecureString`, credentials, script blocks and self-referencing objects with an explicit error instead of reflection noise or a stack overflow.
- URI and header handling: no double encoding of pre-encoded `-Filter`, `-Search`, `-Property`, `-Sort` and `-ExpandProperty`, `#` no longer truncates a path, absolute `-Uri` inputs are preserved, array `-Headers` values are sent, content headers are kept, and a caller's `client-request-id` is left alone.
- Response handling: 204 and empty bodies, HTML and other non-JSON bodies, unparseable JSON, a UTF-8 BOM and a declared charset are all handled without an unhandled exception.
- Failure classification is unified across retries, circuit breaking, batch retry, content download and adaptive pacing, and error records carry a specific `ErrorCategory` rather than `NotSpecified`.
- `Invoke-MgxBatchRequest` writes a per-item error record for every failed item, halts on a chunk refusal, reports never-sent items as such, and keeps applied server writes out of the dead-letter file.
- Dead-letter files and `-Debug` traces redact the same pre-authenticated URLs and sensitive names, and an unwritable dead-letter path is refused before the batch is sent.
- `Export-MgxCollection` and `Sync-MgxDelta` no longer let a second run resume the same interrupted operation, reject checkpoints belonging to another run or an older release, and stop with the files as found rather than re-enumerating over them.

### Changed

- The engine and cmdlet sources now follow upstream's wording again. The fork's earlier comment rewrites were cosmetic and cost a conflict on every upstream release.

## 2.1.1

### Fixed

- `Invoke-MgxRequest` threw `FileNotFoundException` for `System.IO.Pipelines, Version=10.0.0.0` on hosts whose PowerShell 7.6 payload does not carry that assembly, such as the Azure DevOps `windows-2025-g2` image and Microsoft's Linux container images, which unpack PowerShell over a separately installed .NET runtime.

## 2.1.0

Merges upstream `gromedev/mgx` 2.1.1. The module name, version line, target framework and CI remain this fork's.

### Added

- `Get-MgxContent`, which downloads file and media content whole or by byte range (`-First`, `-Offset`/`-Length`). The pre-authenticated download URL is fetched over a second, token-free hop against a host allowlist, so a redirect cannot send a bearer token to an unvalidated host.
- Adaptive request pacing, on by default. Requests are spaced before they are sent, per workload, ahead of the token bucket. Opt out with `Set-MgxOption -NoAdaptivePacing`. The batch pacer's existing AIMD now shares the same rules.
- `Sync-MgxDelta -CheckpointPath` to resume an interrupted enumeration, `-Latest` to baseline state without enumerating, and `-Prefer` for drive delta tokens.
- Telemetry now reports `AdaptivePacingWaitMs`, `AdaptivePacingActivations`, `LastThrottlePercentage`, `PacingState` and `ContentBytesDownloaded`.
- `Invoke-MgxBatchRequest` echoes a caller-supplied `Id`, so a batch is correlated on your own key rather than on URL or output position. Dead-letter records carry it too. Output is unchanged when no `Id` is supplied.
- `Invoke-MgxBatchRequest -FollowNextLink` drains `@odata.nextLink` in sub-responses, merging the pages in through follow-up batches. A page that cannot be read marks that one sub-request `PagingIncomplete` and takes the failing page's `Status`, without discarding the others. `-MaxPage` bounds the drain.
- `tests/benchmarks`, 19 standalone performance scripts. Not run in CI.
- The build now regenerates the compiled help from `Modules/M365DSC.mgx/help` with platyPS and fails when it cannot, so the shipped MAML cannot drift from its source. `tests/Unit/Mgx.HelpFreshness.Tests.ps1` checks the same thing from the other side.

### Fixed

- `Invoke-MgxBatchRequest` emitted no per-item error for a failed batch item unless `-DeadLetterPath` was given and writing that file then threw, so `-ErrorAction Stop` did not trip and `$Error` stayed empty. The per-item errors now run on every batch. Note that these land in `$Error` even under `-ErrorAction SilentlyContinue`, so anything branching on `$Error[0]` may see a batch error it did not before.
- `Get-MgxResilience` and `Export-MgxCollection` declared `[OutputType(typeof(PSObject))]` while emitting `MgxResilienceOutput` and `MgxExportResult`. Both now declare the type they return.
- Enumeration returned part of a collection without an error when a `nextLink` was refused. A refused link now throws, so a truncated result can no longer be mistaken for a complete one.
- `-Debug` wrote pre-authenticated download URLs verbatim, from both redirect headers and response bodies. Capability-carrying URLs and `Location` headers are now redacted.
- Cmdlets reported "run Connect-MgGraph" even when `Microsoft.Graph.Authentication` was not installed at all. Absent and disconnected are now told apart. This closes a gap left when 2.0.3 removed the manifest dependency.
- The rate limiter and HTTP client were disposed on a timer while live clients still held them, so a `Set-MgxOption` call broke long-running exports and `Enable-MgxResilience` sessions minutes later. They are now dropped rather than disposed.
- `-Top` was ignored when combined with `-All`, returning the whole collection.
- `Enable-MgxResilience` lost the wrapped client's `BaseAddress`, breaking `Invoke-MgGraphRequest` with a relative URI, and left the SDK's own retry handler armed inside the wrap, so throttling never reached our pipeline or telemetry.
- `Expand-MgxRelation` handed two input objects sharing an id the same relation instance, so writing to one changed the other. `-Top` also sent a second `$top` when the caller's URI already carried one.
- A non-Graph JSON error body threw from inside the constructor of the exception being built to report it.
- `-WhatIf` did not gate read-only batches, and a failed `$batch` chunk discarded the results of chunks that had already run.
- Export and delta resume dropped, duplicated or reordered items across a range of interruption cases, and a denied or read-only output file ended a sync with an unhandled error on Windows.

### Changed

- Removed the unsupported claim that `Invoke-MgxBatchRequest` races above 200 invocations per second. 500 instantiations well past that rate produce no failures.
- `tests/` is now lowercase, matching upstream, so both test trees can coexist on a case-insensitive filesystem.
- `examples/` is grouped into folders by purpose.
- The module staging target runs on Release only, so a Debug `dotnet test` no longer overwrites a Release-staged module.

### Testing and CI

- The test harness runs both suites behind one entry point and reports them the same way CI does: `## C# Unit Test Results`, `## C# Code Coverage` and `## PowerShell Unit Test Results`. The run summary and a local `Invoke-TestHarness` now share the same trx and Cobertura parsing, so they cannot drift.
- The merged suite was de-duplicated: 119 tests were removed as filler or as duplicates of the same production behavior already covered on the other side, and the `Live`-tagged Pester blocks were dropped because this fork does not ship `tests/Live`. The xUnit suite runs serialized, since the cmdlet-hosting tests inject into process-wide static state.
- Fixed the atomic checkpoint and delta-state save failing under a transient Windows sharing violation, which upstream's own concurrency test caught.
- Code coverage is now collected on every PR build and published to the GitHub Actions run summary, alongside a combined table of the xUnit, E2E and Pester results.
- Added engine tests for `GraphBatchClient`, `PageIterator` and `ConcurrentFanOut`, which previously had no direct coverage: `$batch` chunking at 20 items, per-item 429 retry, the response-count guard, pagination and its SSRF rejection path, and bulk-write partial failure.
- Added `tests/Mgx.E2ETests`, which runs the cmdlets in a real runspace against a WireMock container serving canned Graph responses over HTTPS. HTTPS is required rather than incidental because `NextLinkValidator` rejects any non-https `@odata.nextLink`. A plain-HTTP mock would end pagination after one page while still reporting success.
- The CI workflow is now three jobs. Windows keeps the module build, unit tests and Pester surface tests. The E2E job runs on Linux because Windows runners cannot host Linux containers. A third job merges the coverage from both and writes the summary.
- Internal: `MgxCmdletBase` gained an `internal static` transport override for tests that host the cmdlets without a Graph connection.
- Updated `Testcontainers` to `4.14.0` to fix warning about old and vulnerable `SSH.NET` dependency package, while here update empty constructor `ContainerBuilder()`, which now is obsolete, to `ContainerBuilder(Image)`.
- Updated `Wiremock` docker image to `3.13.2`
- Changed method `ResolveDependency`, from class `AlcInitializer`, from `private` to `internal` for testability
- Added several new tests to increase code coverage

## 2.0.4

- Fixed `Remove-Module M365DSC.mgx` failing and leaving the module permanently loaded. Static-state cleanup now runs in `AlcInitializer.OnRemove`, ahead of the ALC resolver detaching; it previously ran from the module's `OnRemove` scriptblock, which PowerShell invokes *after* that callback, by which point `Polly.Core` was no longer resolvable and the cleanup threw. Only triggered in sessions where no Graph request had run, because `Polly.Core` loads lazily.
- `CA1416` is now an error in both projects, so a Windows-only API reaching the cross-platform code paths fails the build instead of throwing `PlatformNotSupportedException` on a Linux or macOS host.
- Internal: cmdlet lifecycle and JSON-to-`Hashtable` conversion moved from `MgxCmdletBase` to a new `MgxCmdletCore` base class. No change to the cmdlet surface. Structure adopted from upstream 1.0.3; the conversion itself remains this fork's `Hashtable` implementation.
- `build.ps1` now fails before compiling if `<Version>` in `Directory.Build.props` and `ModuleVersion` in `M365DSC.mgx.psd1` disagree.

## 2.0.3

- Removed manifest dependency on `Microsoft.Graph.Authentication` to prevent updating it to a newer version than what is already installed.

## 2.0.2

- Fixed an issue where a JSON string passed to `-Body` was silently dropped. PowerShell does not unwrap `PSObject` when binding to an `object`-typed parameter, so `-Body (@{...} | ConvertTo-Json)` arrived wrapped, missed the string branch of the serializer, and was serialized as `{}`. The request went out with an empty body and Graph answered with an empty result, without an error anywhere.
- Write responses that carry a collection envelope (`{"value":[...]}`), as returned by action endpoints such as `/directoryObjects/getByIds`, `/getMemberGroups` and `/checkMemberGroups`, are now unwrapped into one object per element, matching what GET already did.
- Added `-Debug` request/response tracing to every cmdlet, covering single requests, pagination, fan-out and `$batch`.
- Fixed the `SdkVersion` header, which still announced `mgx/0.3.0` on every Graph request. It is now derived from the assembly version, set once in `Directory.Build.props`, and a test fails the build if it ever drifts from `ModuleVersion` in the module manifest.
- `-Body` on a GET request now warns instead of being silently ignored, an empty or whitespace body falls back to `{}` instead of sending a zero-length JSON request, and a batch item whose body is not valid JSON now fails on its own instead of aborting the whole batch.

## 2.0.1

- Fixed an issue where Mgx cmdlets kept using the credentials of the first `Connect-MgGraph` call in a session. The cached HTTP client was keyed on tenant id alone, so reconnecting to the same tenant with a different application, certificate, account, or scope set silently reused the previous identity and its permissions.
- Fixed an issue when `Enable-MgxResilience` was active. Its wrapper around the Microsoft.Graph SDK client stayed bound to the pre-reconnect client. Resilience is now re-injected automatically when the identity changes. If that is not possible, a warning names `Enable-MgxResilience` as the fix.
- The current auth context is now read from `GraphSession` directly instead of invoking `Get-MgContext` on every request, removing a PowerShell runspace round-trip from the hot path. `Get-MgContext` remains the fallback.
- Fixed an issue where a single throttling episode slowed `Invoke-MgxBatchRequest` for the rest of the session. A 429 halves the write pacing rate and the reduced rate is persisted across calls, but nothing ever raised it again. The rate now recovers after two consecutive chunks without a 429, it adds back a tenth of the configured rate, and five minutes without any throttling restores the configured rate outright. Both adjustments are reported under `-Verbose`.
- Fixed an issue where `Set-MgxOption -TotalTimeoutSeconds` did not reach the HTTP client. `HttpClient.Timeout` is fixed once the first request has been sent, so the cached client kept the timeout it was built with. The client is now rebuilt when the value changes.
- Fixed an issue where the internal type cache was never invalidated. Re-importing `Microsoft.Graph.Authentication` (a different version, or into a fresh load context) left Mgx resolving `GraphSession` to the previous assembly's type, and therefore to a different singleton than the one the SDK was using. The cache is now dropped whenever an assembly loads.

## 2.0.0

**Breaking changes.**

- **BREAKING:** The module is now published as `M365DSC.mgx` instead of `mgx`. Install with `Install-Module M365DSC.mgx` and import with `Import-Module M365DSC.mgx`. The manifest, root module, and format file were renamed to match. Cmdlet names are unchanged (`Invoke-MgxRequest`, `Get-MgxTelemetry`, ...), so only the install/import lines in existing scripts need updating.
- **BREAKING:** `Invoke-MgxRequest`, `Invoke-MgxBatchRequest`, `Expand-MgxRelation`, and `Sync-MgxDelta` now emit case-insensitive `Hashtable`s instead of PSObjects, so results work directly with `-is [hashtable]`, `.ContainsKey()`, and splatting. Two consequences:
  - Graph property order is no longer preserved (a `Hashtable` is unordered).
  - The `Mgx.User`, `Mgx.Group`, `Mgx.Application`, `Mgx.ServicePrincipal`, `Mgx.DirectoryRole`, and `Mgx.BatchResult` table views were removed. PowerShell always renders an `IDictionary` with the built-in Name/Value view, so a custom view can never be selected. Use `Format-Table` or `Select-Object` explicitly to pick columns.
- **BREAKING:** The `@odata.type` property is now returned verbatim instead of being renamed to `ODataType`, matching the Graph API response. Code reading `.ODataType` must read `.'@odata.type'` instead. This also fixes round-tripping: a read result piped into `-Body` on PATCH/POST no longer sends a bogus `ODataType` field.
- `Expand-MgxRelation -InputObject` and the `Invoke-MgxRequest` fan-out pipeline parameter now accept hashtables, `PSCustomObject`s, and (for fan-out) bare ID strings. Previously a piped hashtable bound silently as its type name, producing a corrupt URL.
- `Invoke-MgxBatchRequest` accepts hashtables with `Url`/`Method`/`Body` keys, so its own output can be piped back into it.

## 1.0.3

*Upstream release, merged into this fork at 2.0.4. The `SdkVersion` fix listed here was already
solved differently in 2.0.2 (derived from the assembly version rather than a hand-maintained
constant), so upstream's constant and its build gate were not carried over.*

- Fixed `Remove-Module Mgx` failing and leaving the module loaded. Static-state cleanup moved into `AlcInitializer.OnRemove`, ahead of the ALC resolver detaching; it previously ran from the module `OnRemove` scriptblock, by which point `Polly.Core` was unresolvable. Only triggered when no Graph request had run in the session
- Fixed the `SdkVersion` request header reporting `mgx/0.3.0` regardless of the installed version. It now matches the module version, and `build.ps1` fails the build if the constant and the manifest ever disagree
- Extracted cmdlet lifecycle and JSON conversion to `MgxCmdletCore`. Internal refactor; no change to the cmdlet surface
- Treat `CA1416` as an error in both projects, so a Windows-only API reaching the cross-platform code paths fails the build instead of throwing `PlatformNotSupportedException` on Linux or macOS

## 1.0.2

- Fixed Linux install: lowercased the manifest, module and format filenames for case-sensitive filesystems.
- Updated the about_Mgx_Tuning version reference to v1.0.1.

## 1.0.1

- Added tab completion for the Uri parameter on all cmdlets that accept Graph API paths (Invoke-MgxRequest, Invoke-MgxBatchRequest, Export-MgxCollection, Expand-MgxRelation, Sync-MgxDelta)
- Extracted `CircuitBreakerMessage` protected property on `MgxCmdletBase` to eliminate repeated inline circuit breaker message strings across six cmdlet files
- Removed redundant XML doc comments on self-documenting members in `MgxCmdletBase` and `ResilientGraphClient`
