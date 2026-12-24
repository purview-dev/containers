# Agent Instructions

## Purpose and authority

This repository contains `Purview.Containers`, a Testcontainers-style library for .NET that runs throwaway
Linux containers for integration testing on **Microsoft WSL Containers (WSLC)** — the Windows runtime with
no Docker installation — or on **Docker** through Testcontainers, plus the service modules (`PostgreSql`,
`Redis`, `MsSql`, `RabbitMq`, `Azurite`, `Nats`, `MySql`, `AzureKeyVaultEmulator`,
`AzureServiceBusEmulator`).
`docs/wiki/Backends.md` is the consumer guide to choosing and configuring a backend; keep it up to date
whenever a target framework, a backend package or the `buildTransitive` assets change.

- This file is the repository-wide source of truth for AI agents. A more-specific `AGENTS.md` in a subtree, if
  one is ever added, takes precedence for that subtree.
- `.github/copilot-instructions.md` defers to this file.
- Follow explicit user instructions first, then the nearest applicable repository instructions, then
  established code patterns.
- Operate only in this repository unless the user explicitly expands the scope.
- Never read, copy, log, or commit secrets from excluded files, environment variables, user profiles, local
  configuration, test output, or registry credentials.

## Source of truth and layout

| Path | Purpose |
| --- | --- |
| `src/Containers.slnx` | Canonical solution for restore, build, test and pack |
| `src/src/Containers` | Umbrella package (`Purview.Containers`, `net10.0` and `net11.0`): references `Core` and both backends; no code of its own |
| `src/src/Core` | Backend-neutral abstractions (`Purview.Containers.Core`, `net10.0` and `net11.0`, namespace `Purview.Containers`): `IContainer`/`ContainerConfiguration`, `ContainerBuilder`, `ContainerBase`, `IContainerBackend`/`ContainerBackends`, wait strategies, images, networking, mounts, diagnostics |
| `src/src/Wsl` | WSL Containers backend (`Purview.Containers.Wsl`, multi-target `net10.0`/`net11.0` facades + `net10.0`/`net11.0` `-windows10.0.19041.0` implementations): `WslContainerBackend`, the shared session runtime, `WslContainer`, `WslContainerSession`, and the portable facade (`WslPayload`, `*.Facade.cs`) that loads the implementation at run time |
| `src/src/Docker` | Docker backend (`Purview.Containers.Docker`, `net10.0` and `net11.0`): `DockerContainerBackend` + `DockerContainer` over Testcontainers |
| `src/src/Environment` | Standalone CLI bind-sharing resolver (`Purview.Containers.Environment`, `net10.0` and `net11.0`); BCL-only, no backend or Aspire dependency |
| `src/src/Aspire` | Optional `Purview.Containers.Aspire` adapter; translates bind sources at `BeforeResourceStartedEvent` without changing endpoints or named volumes |
| `src/src/<Module>` | Service modules (`Purview.Containers.<Module>`, `net10.0` and `net11.0`); each is a thin layer over the abstractions and carries a bespoke `Sdk/README.md` |
| `src/src/<Project>/Sdk` | Package-only assets. `Sdk/README.md` is packed as the package README (suppressing the repo-root README); `Sdk/buildTransitive/**` ships MSBuild assets to consumers (the abstractions' backend registration, each backend package's own registration entry, and the WSL backend's consumer defaults and guards) |
| `src/tests` | TUnit unit (`*.UnitTests`) and container integration (`*.IntegrationTests`) projects: the WSLC suites need a WSLC host, `Docker.IntegrationTests` and `Modules.DockerIntegrationTests` need a Docker daemon |
| `src/tools/WslHostProbe` | Host probe the WSLC workflows run before the tests (`just probe-wsl` runs it locally): prints `WslContainerRuntime.GetInfoAsync()` and exits non-zero with the library's actionable reasons when the host cannot run WSLC |
| `docs/wiki` | User-facing documentation wiki, aggregated by the purview-dev website. `Backends.md` is the consumer guide to choosing and configuring WSLC or Docker |
| `samples/getting-started` | Runnable consumer-shaped samples (WSLC and Docker) built with the solution; `just sample-wsl` / `just sample-docker` |
| `mkdocs.yml` | Wiki site configuration (`docs_dir: docs/wiki`) |
| `src/Directory.Build.props` / `src/Directory.Build.targets` | Solution-wide SDK import, package metadata and the shared package icon |
| `.config/purview-build.json` | Shared `Purview.Build` pipeline configuration: solution, test discovery/filter and the **exhaustive** pack-validation manifest |
| `Directory.Build.rsp` | Purview.BuildSdk-managed MSBuild response file: enables the .NET 11 multithreaded build (`-mt`) and disables node reuse (`-nr:false`). Delete its marker line to take ownership |
| `Justfile` / `.build/just/` | Supported local workflow commands: the root `Justfile` holds this repository's own recipes (`test` override, `verify-consumers`, samples) and imports the shared modules in `.build/just/`, copied verbatim from the `purview-buildsdk-justfile` skill - change them there, not here |
| `skills` | The agent skills this repository authors and publishes |
| `.agents/skills` | Skills installed from other repositories by the skills CLI (gitignored; `skills-lock.json` is the tracked record) |

## Standard workflow

1. Read this file, inspect the working tree, and locate the implementation, tests, documentation and existing
   patterns relevant to the task.
2. Confirm behaviour from code and tests rather than relying on memory or documentation alone.
3. Make the smallest coherent change. Preserve public behaviour unless the task explicitly changes it.
4. Update tests for fixes and behaviour changes. Update documentation when public behaviour changes.
5. Run the narrowest meaningful validation first, then broader validation in proportion to risk.
6. Review the diff for unrelated edits, generated noise, compatibility risks, and missing docs or tests.

## Runtime invariants

- Shared extended APIs cover entrypoint/user/labels, exec overrides, resource copy, one-shot exit waits,
  managed bridge networks/aliases, Linux capabilities, session host loopback, builds and reuse. WSLC uses
  the managed `Microsoft.WSL.Containers` 3.1.0 SDK for lifecycle, images, networks, capabilities and host
  loopback, and the SDK-owned session with a bounded `wslc` subprocess only for SDK-missing capabilities
  (entrypoint/user/labels, copy, builds, reuse); ordinary SDK-only consumers need no CLI. `wslc` is
  found on PATH or at `%ProgramFiles%\WSL\wslc.exe`.
- **The WSLC backend is x64 only** (no ARM64 or x86 payload; `PCC0002` rejects a non-x64 Windows
  consumer and the facade reports `wsl` unavailable in a non-x64 process). The WSL floor is
  `MinimumWslVersion` in `Directory.Packages.props` (it follows the `Microsoft.WSL.Containers` SDK
  pin) and is enforced at run time by `WslRequirements`. Do not add a Windows-build check: WSL owns
  that floor and reports `WSL_E_OS_NOT_SUPPORTED`. Every unavailable/incompatible reason must name its
  fix, including the pre-release alternative while the floor tracks a pre-release WSL (for example
  "Run 'wsl --update', or 'wsl --update --pre-release' if the stable channel does not offer WSL 3.1.0
  yet"). The authoritative host list is
  [Consumer Requirements](docs/wiki/Consumer-Requirements.md#host-requirements-wsl-containers-backend).
- Never swallow caller cancellation as a successful exec/stop. Startup is a total five-minute managed
  budget; exec defaults to one minute, stop to 15 seconds and cleanup to 30 seconds. Synchronous WSLC
  native calls cannot be safely interrupted; never advertise hard zero-hang guarantees.
- Disposal cleanup mirrors Testcontainers (`WithCleanUp`, default `true`): disposing removes the
  container, and Docker also removes anonymous volumes; named `WithVolumeMount` volumes are retained.
  `WithCleanUp(false)` stops and retains the container. Auto-remove is off by default, is independent
  of cleanup, and wins once the init process exits.
- WSLC named volumes are session-scoped but persist in the session's storage VHD. Named volumes on both
  backends are retained by default; `ContainerCleanup.CleanUpVolumesOnExit` (or
  `PURVIEW_CONTAINERS_CLEAN_VOLUMES=true`) deletes the volumes the backend created at process/session
  termination, after removing the containers that used them.
  `WslContainerRuntimeOptions.CleanUpVolumesOnTerminate` overrides the shared switch;
  `IContainerBackend.CleanUpAsync` is the explicit path. Never delete the shared image store or host
  bind mounts.
- Reuse is explicit, named, incompatible with auto-remove, and implies cleanup off. Docker follows
  Testcontainers; WSLC reuse is session-scoped. Explicit deletion bypasses reuse retention. Dispose
  containers before managed networks or built images. CLI diagnostics must not echo environment/build
  output.
- Restart an exited WSLC reusable container through the CLI **before** reopening its SDK event handle.
  Calling native `Start()` after attaching that handle fails with "Process handle has already been attached".
- Docker pre-start resource archives run inside Testcontainers' synchronous `Created` event, before init
  startup, with the startup cancellation token. Do not use its directory mapping overload: it drops empty
  directories. Both backends share the archive builder and preserve exact file targets.

- **One shared, process-wide session** (`WslContainerRuntime.Instance`), lazily started, named
  `purview-{pid}-{random8}`. Container isolation comes from unique names and unique host ports, not from extra
  sessions.
- **Crash residue is swept before the first session starts.** A process killed by a timeout or CI
  cancellation cannot run its exit hook, so its session and per-session storage directory survive.
  `WslSessionSweeper` terminates `purview-*` and legacy `wslc-*` sessions whose name-embedded creator PID
  is no longer alive, then deletes their `%LOCALAPPDATA%\Purview\WslContainers\sessions` directories.
  After the session opens the shared store it also removes stale containers whose generated
  `{image}-{pid}-{6 hex}` name embeds a dead PID, and prunes unused anonymous volumes. Live PIDs, the
  `wslc-cli-*` session and other tools' sessions are never touched. The sweep is best-effort and
  bounded; `WslContainerRuntime.SweepOrphanedSessionsAsync()` exposes the session sweep explicitly and
  `CleanUpAsync()` also removes container residue. Do not widen the name match or drop the PID liveness
  check.
- **Images are shared by default** (`StorageMode.Shared` → `%LOCALAPPDATA%\Purview\WslContainers\images`). A
  session exclusively locks its `storage.vhdx`; the runtime verifies the store once and falls back to an
  isolated per-process store on a sharing violation (`0x80070020`). Do not remove that fallback.
- **All session-mutating operations are serialised** through the runtime's gate (concurrent `Start` can fail
  with `0x8000FFFF`). Keep new lifecycle paths inside it.
- **Random host ports are native** (`windowsPort=0`) and read back from the container's mapped ports — never
  probe for a free port.
- **Default networking is `Bridged`**; only IPv4 loopback is mapped, and UDP is unsupported
  (`ContainerNotSupportedException`).
- **One backend registry per process** (`ContainerBackends`): backend packages register themselves through
  the generated module initializer, `ResolveAsync()` returns the pinned backend, the
  `PURVIEW_CONTAINERS_BACKEND`-selected backend, or the first *usable* registered backend in
  auto-priority order (`IContainerBackendPreference.AutoPriority`, lowest first; `wsl` is 0 and `docker`
  is 100, so WSLC is preferred when both are usable), and an empty/unusable registry throws
  `ContainerBackendUnavailableException` naming the fix. A named or pinned backend never silently falls
  back. A module must never reference a backend package — it resolves through the registry.
- **`DisposeAsync` is idempotent** and never terminates the shared session; a process-exit hook disposes the
  session so its name is released.
- **Secrets use `Secret`** and must never reach logs, names, `ToString()` or diagnostics (they are redacted).
- **Docker bind sources on Windows** are translated only for a verified local WSL2 engine: match the
  connected loopback TCP daemon's ID against running distributions before invoking that distribution's
  `wslpath`. Never assume the default distribution or `/mnt`, rewrite remote/Desktop paths, or change
  named volumes and mount access modes.
- The standalone `Environment` package is a separate, opt-in CLI path: it verifies native, running-WSL
  and explicit shared-remote candidates with two-way file markers. It does not replace the Docker
  backend's daemon-identity detection or the Microsoft WSL Containers backend. Keep the resolver
  BCL-only and the Aspire dependency in the adapter; neither is included in the umbrella package.

## Consumer requirements and compatibility

- The packages split by framework and support **.NET 10 and .NET 11 only** (`.NET 8` and `.NET 9` are
  dropped): `Purview.Containers.Core` (abstractions) and the service modules target **`net10.0` and
  `net11.0`** on any platform. `Purview.Containers.Wsl` is **multi-target**: `net10.0`/`net11.0` (portable
  facades) and `net10.0-windows10.0.19041.0`/`net11.0-windows10.0.19041.0` (the WSLC implementations).
  `src/Directory.Build.props` selects Purview.BuildSdk's `Supported` target-framework set
  (`PurviewTargetFrameworkSet=Supported`, `net10.0;net11.0` in BuildSdk 2.4.0) for every project that
  declares no target of its own, and pins that set to `net11.0-windows10.0.19041.0` for `src/tests` so
  the WSLC tests bind the implementation. `Wsl.csproj` derives its four targets from the same set (each
  supported framework plus its `-windows10.0.19041.0` build) and selects files with a
  platform-identifier condition (never a literal TFM). The Docker integration projects
  declare `net10.0` directly so they run on Linux **and** keep the lowest supported framework under test.
  The contract, the failures that enforce it and the CI workarounds are documented in
  [Consumer Requirements](docs/wiki/Consumer-Requirements.md); update that page whenever a target
  framework, the `buildTransitive` defaults, the payload layout or the `PCC0001`/`PCC0002` guards change.
- The `net11.0` builds are compiled with `runtime-async=on` and the C# 15
  `updated-memory-safety-rules` tier. Purview.BuildSdk 2.4.0 makes both **opt-in**, so
  `src/Directory.Build.props` sets `PurviewRuntimeAsync=true` and `MemorySafetyRules=2` explicitly; do not
  remove them. The runtime manages suspension instead of compiler-generated state machines, which lowers
  async overhead and makes live stack traces name the real methods. `Wsl.UnitTests/BuildFeatureTests.cs`
  guards both. The `net10.0` builds keep the classic state machines. Because `closed` hierarchies require
  `System.Runtime.CompilerServices.IsClosedTypeAttribute` and C# unions require `UnionAttribute` (both
  .NET 11 runtime types), neither is used: no public hierarchy here is closed anyway — `WaitStrategy`,
  `ContainerException` and the backend interfaces are documented extension points.
- `Purview.Containers.Wsl` ships `Sdk/buildTransitive/Purview.Containers.Wsl.{props,targets}` so consumers
  inherit `WindowsSdkPackageVersion`/`PlatformTarget` defaults, a clear error for an unsupported target
  framework (`PCC0001`) or a non-x64 Windows consumer (`PCC0002`), and — for a platform-neutral consumer
  on a Windows build host — a copy of the x64-only WSLC implementation payload (`payload/win-x64/`,
  copied to `wslc/`) that the portable facade
  loads at run time. Those assets are framework-agnostic, so NuGet never raises `NU1202` at restore time;
  the guards are the fail-fast path. Keep them, and keep the `RequiredContent` entries (including
  `payload/**`) that declare them. They belong to the WSL backend package only.
- `Purview.Containers.Core` ships `Sdk/buildTransitive/Purview.Containers.Core.{props,targets}`, which turn
  the `PurviewContainersBackends` list (each backend package appends its own entry) into a generated
  module initializer in the consuming assembly. That is how a package consumer's process discovers its
  backend without reflection or assembly scanning. A project-reference consumer (this repository's own
  tests) registers explicitly instead — `WslcTest.EnsureBackendRegistered()`.
- `src/Directory.Build.props` sets `EnableWindowsTargeting=true` because the shared CI agent is
  `ubuntu-latest`; removing it fails the pipeline with `NETSDK1100`.
- Versions stay on a `-prerelease.N` suffix until the stable 1.0.0 release, which includes the WSL
  Containers backend. The docs, README and package READMEs must not carry experimental or preview
  notices.

## Module rules

- A module supplies only defaults: image, ports, environment, module configuration (`WithXxx`), a readiness
  strategy, and connection-string/endpoint accessors. It must not duplicate runtime infrastructure.
- New modules follow the shape in [Contributing Modules](docs/wiki/Contributing-Modules.md): a
  `ContainerConfiguration`-derived record, a `ContainerBuilder<TBuilder, TContainer, TConfiguration>`
  subclass, and a container deriving from `ContainerBase` that exposes
  `GetConnectionString()`/endpoints built from `GetMappedPublicPort`. Take an `IContainerBackend` in the
  builder and container constructors and pass it through as `new MyContainer(configuration, Backend)` — a `null` backend is resolved on start via `ContainerBackends.ResolveAsync()`; a
  module package must never reference `Purview.Containers.Wsl` (that is what keeps it runnable on any
  backend and restorable on Linux).
- Prefer verifying the service for readiness (exec a readiness command or open a host client connection) over
  a bare TCP check. Where an image reports readiness too early (MySQL), a log match is wrong.
- SQL Server requires an explicit `AcceptLicense()` call; never accept licensing terms on the caller's behalf.
  `MsSqlBuilder` also enables `WithPrivileged()` by default: the non-root `mssql` user in the 2025 image
  cannot create `/.system` on WSLC, and the managed SDK has no per-container user override. Callers can
  opt out with `WithPrivileged(false)`.

## Packaging and validation

- Every project under `src/src` sets `<IsPackable>true</IsPackable>` **literally** in the `.csproj`: the SDK
  resolves `IsPackable` by scanning the project file, and the package metadata/icon conditions in
  `src/Directory.Build.props` depend on it.
- Each package ships `lib/$(TFM)/<Assembly>.{dll,xml}`, `README.md` (from `Sdk/README.md`) and
  `purview-logo-light.png`. PDBs ship only in the `.snupkg`. MSBuild assets are per package and must be
  named after their own package id for NuGet to import them: `Purview.Containers.Core` ships
  `buildTransitive/Purview.Containers.Core.{props,targets}` (backend registration),
  `Purview.Containers.Wsl` ships `buildTransitive/Purview.Containers.Wsl.{props,targets}` (consumer
  defaults and guards) and `Purview.Containers.Docker` ships
  `buildTransitive/Purview.Containers.Docker.props` (its registration entry). The umbrella
  `Purview.Containers` ships none of its own; `Core`'s and the backends' assets reach its consumers
  transitively. See
  [Consumer requirements and compatibility](#consumer-requirements-and-compatibility).
- `PackValidation.RequireExplicitContent` defaults to `true`, so `.config/purview-build.json`'s `RequiredContent` is
  the **exhaustive** manifest: a produced package with no rule, or a packed entry matched by no glob, fails
  validation. Adding or removing packaged content means updating that map.
- Validate with `just pack` and `just pipeline-pack-validate`.

## Testing

- Test assemblies are categorised by the SDK: `*.UnitTests` → `Unit`, `*.IntegrationTests` → `Integration`.
- `.config/purview-build.json` keeps test discovery to `*UnitTests.csproj`, so the shared Ubuntu pipeline
  never launches a Windows-targeted WSLC test app. `TestFilter` remains `/*/*/*/*` so widening discovery
  runs every category; `just test` is the all-tests command. The
  **Docker** integration suites (`Docker.IntegrationTests`, `Modules.Docker.IntegrationTests`) run in the
  `.github/workflows/pr.yml` `integration-docker` job on `ubuntu-latest`. The **WSLC** contract suite runs
  on a hosted `windows-2025` runner in the same workflow, and the full WSLC module matrix runs nightly in
  `.github/workflows/integration-wsl.yml`. The suites' skip helpers honour
  `PURVIEW_CONTAINERS_REQUIRE_BACKEND`, so a missing or incompatible runtime fails the job instead of
  silently skipping every test.
- Test projects run **serially** (`.config/purview-build.json` sets `Build:MaxTestParallelism` to `1`;
  `just test` passes `--max-parallel-test-modules 1`): a session exclusively locks its image-store VHD, so
  parallel assemblies fail with `0x80070020`. Within a project, container suites cap their own parallelism
  (`[NotInParallel]` for the service modules and `ModuleDockerTests`, a `ParallelLimiter` of two for
  `Wsl.IntegrationTests`) to avoid stampeding the Docker daemon and the WSLC session VM on a cold run.
- Integration retries are **project-level run-time options**, not assembly attributes: the test projects
  reference `Microsoft.Testing.Extensions.Retry` and the integration commands pass
  `--retry-failed-tests 2 --retry-failed-tests-delay 5s`. A retry restarts the test host (fresh WSLC session); do
  not reintroduce a TUnit `[Retry]` assembly attribute.
- Use the shared `WslcTest` helper in `src/tests/SharedTestingFramework` for WSLC integration
  skip/availability checks; the Docker suites use their own `DockerTest` helper. Unit tests may use the
  modules' `BuildConfigurationForTesting()` internal hook.
- **Unit tests must never load the WSL Containers SDK at run time.** The `*.UnitTests` projects run on
  the shared **Linux** CI agent (`ubuntu-latest`). The `Microsoft.WSL.Containers` assembly's module
  initializer loads the Windows-only native `wslcsdk.dll`, so the first run-time use of *any* SDK
  type fails there with `TypeInitializationException` / `DllNotFoundException` (`Unable to load shared
  library 'wslcsdk.dll'`), even though the same test passes on a Windows machine. In a unit test (and
  in any code path a unit test reaches), never pass, box, construct, call or enumerate an SDK type
  such as `Component`, `ServiceVersion` or `WslcService`.
  - Keep testable logic SDK-free and map SDK values at the single call site that already runs
    against the SDK. For example, `WslComponent` (in `WslRequirements.cs`) mirrors the SDK's
    `Component` flags, and `WslContainerRuntime.GetInfoAsync` converts with
    `(WslComponent)(int)component`.
  - When mirroring an SDK enum, define its values *from* the SDK constants
    (`VirtualMachinePlatform = Sdk.Component.VirtualMachinePlatform`). The compiler folds them into
    this assembly, so the values cannot drift and nothing loads the SDK.
  - Reproduce the Linux condition locally before pushing: delete every `wslcsdk.dll` under
    `src/tests/Wsl.UnitTests/bin/<Configuration>/net11.0-windows10.0.19041.0/` and run
    `Wsl.UnitTests`; rebuild to restore it.
- `Wsl.UnitTests/ConsumerRequirementsTests.cs` guards the published target framework of the Windows
  build this project binds (`.NETCoreApp,Version=v11.0` plus `Windows10.0.19041.0`), and
  `Wsl.UnitTests/BuildFeatureTests.cs` guards that the net11.0 build has no compiler-generated async
  state machines; keep both in step with
  [Consumer Requirements](docs/wiki/Consumer-Requirements.md).
- `just verify-consumers` packs and then builds throwaway consumer projects to assert the documented
  guard errors and workarounds. It restores from nuget.org, so it stays out of the `[Category=Unit]`
  filter and is a local/explicit step.

## Local commands

```text
just build                            # dotnet build (Debug)
just test '/*/*/*/*[Category=Unit]'   # unit tests only
just lint-check / just lint-fix       # CSharpier check / format
just pack                             # build + dotnet pack into ./artifacts
just verify-consumers                 # build throwaway consumers against the packed packages
just pipeline-pack-validate           # restore, build, lint, test, pack, validate
just scrub                            # build-server shutdown, delete bin/obj and artifacts, forced restore
```

Commit messages follow Conventional Commits enforced by the `commit-msg` lefthook
(`.config/lefthook.yml` → `npx commitlint`); allowed types are in `commitlint.config.mts`.

## Versioning and releases

- `package.json` is the authoritative release and package version. Do not diverge project versions by hand.
- `.github/workflows/pr.yml` builds and tests pull requests **and every push to `main`** through the
  shared `purview-dev/build/.github/workflows/purview-build.yml`, with pack and validation enabled (plus
  the Docker and WSLC contract jobs); superseded PR runs are cancelled, `main` runs are not.
- `.github/workflows/release.yml` runs the shared release action with `release-mode: NuGet` on **every
  push to `main`** (or a manual dispatch): merging a `package.json` version bump into `main` publishes it.
  `.config/purview-build.json` sets the `ReleaseOnMain` eligibility policy; a version whose
  `v<version>` tag already exists is skipped (`REL002`), so a merge without a bump publishes nothing and
  every release needs a new `package.json` version. Release runs are never cancelled in flight
  (`cancel-in-progress: false`): a run cancelled between publishing and tagging would leave a published
  version with no tag. The nuget.org Trusted Publishing policy is registered against the file name
  `release.yml`, so keep the file name. See
  [Release Flow](docs/wiki/contributing/Release-Flow.md).
- `.github/workflows/integration-wsl.yml` runs the WSLC integration suites. The fast contract suite runs on
  a hosted `windows-2025` runner on every pull request from `pr.yml`; the full service-module matrix runs
  nightly on `windows-2025` and can be dispatched manually against either the hosted runner or a
  self-hosted Windows runner with the custom `wslc` label (documented in [Testing](docs/wiki/contributing/Testing.md)).
  The WSLC suites run on the hosted `windows-2025` runner (GitHub's hosted `windows-2022` runner cannot
  run them). The WSLC jobs build first and then run `.github/actions/provision-wslc`, which probes the
  host with the library's own `GetInfoAsync()` (`src/tools/WslHostProbe`) and updates WSL only while the
  host is not usable — stable channel first, the pre-release channel as a fallback — so a floor that
  tracks a pre-release SDK still runs and an already-usable runner is never touched; the self-hosted job
  passes `update: false` and only verifies. Never gate a WSLC job on a `wslc version` comparison against
  the pin: the probe is the compatibility decision. `.github/actionlint.yaml` declares the custom label.
- The workflows pin `dotnet-version` to `global.json`'s `sdk.version`; keep them in sync, and keep
  `.config/purview-build.json` pointing at `src/Containers.slnx`. The shared workflow runs on
  `ubuntu-latest`, which is why `EnableWindowsTargeting=true` must stay in `src/Directory.Build.props`.

## Completion checklist

Before handing work back:

- Confirm the requested behaviour and scope are satisfied, and only intended files changed.
- Review public API, package-content and dependency-direction implications.
- Update the affected package `Sdk/README.md`, the root `README.md`, `docs/wiki` (plus `_Sidebar.md` and
  `mkdocs.yml` for new pages), `AGENTS.md` and `.config/purview-build.json` when the change affects them.
  `docs/wiki/Consumer-Requirements.md` is the contract every consumer-facing change has to keep
  accurate, and `just verify-consumers` is the check that proves it.
- Watch for the packaging traps: a new packable project missing `<IsPackable>true</IsPackable>` or a
  `RequiredContent` entry, and a new `Sdk/README.md` that does not describe its own package.
- Run the appropriate build, test, formatting and pack checks in proportion to risk.
- State exactly what validation ran. If a check was skipped or blocked, give the concrete reason and the
  remaining risk.

## Agent skills

Authored skills live in the repository-root `skills/` folder. **Nothing packs them into a NuGet
package** - `Purview.BuildSdk` 1.0.6 removed skill packaging and the build-time `.agents/` mirror
outright. The skills CLI clones the *git* repository and only discovers a root `skills/` folder, so
that is the one delivery route.

`.agents/skills/` is the CLI's install location for skills from **other** repositories, and is
gitignored. This repository's own skills are never installed into it - that would leave two copies to
drift apart. Read them at their authored path, `skills/<name>/SKILL.md`.

```bash
npx skills add purview-dev/containers
```

| Skill | Answers |
| -- | -- |
| `skills/purview-containers-quickstart/` | which package, how a backend is chosen, a first container, a typed module, connection strings |
| `skills/purview-containers-lifecycle/` | start/stop/dispose semantics, cleanup guarantees, wait strategies, WSLC networking |
| `skills/purview-containers-testing/` | the test tiers, why modules run serially, pinning a backend, the CI shape |
| `skills/purview-containers-consumer-requirements/` | the target-framework contract, `PCC0001`/`PCC0002` and the other consumer build errors |
| `skills/purview-containers-capabilities/` | parity APIs, networks/aliases, copy, builds, reuse, cancellation and SDK/CLI boundaries |

Every skill carries the `purview-containers` prefix. Skills install into one flat directory per
agent, shared with every skill a developer has installed from anywhere, so an unprefixed name
collides and the loser is whichever installed second.

`src/tests/Repository.UnitTests/SkillTests.cs` validates them on every test run through
`Purview.Skills.Testing`. The `[InheritsTests]` attribute there is load-bearing - TUnit does not walk
base types during discovery, so without it the run is green and nothing is checked.

A relative link from one `SKILL.md` into another skill's folder is a rule violation: only a skill's
own folder is installed with it. Name the other skill in prose instead.
