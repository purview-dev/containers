# Purview.Containers.Wsl

The **WSL Containers (WSLC) backend** for [`Purview.Containers.Core`](https://www.nuget.org/packages/Purview.Containers.Core):
throwaway Linux containers for .NET integration testing built directly on the `Microsoft.WSL.Containers`
3.1.0 managed API, with **no Docker installation**, Docker.DotNet or Testcontainers dependency.
Lifecycle, images, named networks and aliases, Linux capabilities and session host-loopback support all
use the managed SDK. Capabilities still missing from it use a bounded `wslc` CLI fallback in the same
session: entrypoint/user/labels, reuse, file copy and Dockerfile builds require the `wslc` CLI that
ships with WSL (found on PATH or at `%ProgramFiles%\WSL\wslc.exe`).

```bash
dotnet add package Purview.Containers.Wsl
```

Reference this package (or a service module) and containers run on WSLC. The package is
**multi-target**: `net10.0` and `net11.0` builds (portable facades) and
`net10.0-windows10.0.19041.0` and `net11.0-windows10.0.19041.0` builds (the implementations). A
Windows-targeting project binds the matching implementation; a platform-neutral project binds the facade,
which loads the implementation at run time on a Windows host and reports `wsl` as unavailable elsewhere. The
`net11.0` builds are compiled with `runtime-async=on`. It registers itself as the `wsl` backend in the
consuming assembly. To also run the same test code on Docker in Linux CI, reference
[`Purview.Containers.Docker`](https://www.nuget.org/packages/Purview.Containers.Docker) (or the umbrella
[`Purview.Containers`](https://www.nuget.org/packages/Purview.Containers), which brings both backends).

> **Running in CI, or on a machine without WSL Containers?** With only this package referenced, `wsl` is
> reported unavailable and there is **no** backend to fall back to. Add `Purview.Containers.Docker` or use
> the umbrella `Purview.Containers`, and `auto` (the default) falls through to Docker. Pin instead with
> `PURVIEW_CONTAINERS_BACKEND=wsl|docker` or `ContainerBackends.Use(...)` — see
> [Backends: WSLC or Docker](https://github.com/purview-dev/containers/blob/main/docs/wiki/Backends.md).

## Requirements

- **An x64 Windows host where WSL 2 runs** (Windows 11, Windows 10 version 2004 or later with current
  updates, or Windows Server 2025), with virtualisation enabled in the firmware and the Virtual Machine
  Platform feature on. ARM64 and x86 are not supported.
- **WSL 3.1.0 or later**: `wsl --install --no-distribution` on a new host, then `wsl --update --pre-release`
  — 3.1.0 is on the pre-release channel today, and `wsl --update` alone is enough once it ships stable. The
  floor follows the bundled
  `Microsoft.WSL.Containers` SDK and is checked at run time; an older WSL is reported with the fix. The
  library adds no Windows-version check of its own: WSL decides, and reports `WSL_E_OS_NOT_SUPPORTED`.
  Tested on Windows 11 23H2 and Windows Server 2025; the full list is in the
  [host requirements](https://github.com/purview-dev/containers/blob/main/docs/wiki/Consumer-Requirements.md#host-requirements-wsl-containers-backend).
- **A .NET 10 or .NET 11 project** (.NET 8 and .NET 9 are not supported). The recommended target
  framework is platform-neutral (`net10.0` or `net11.0`): it binds the facade and gives you automatic
  WSLC-or-Docker selection. A Windows target framework
  (`net10.0-windows10.0.19041.0` or `net11.0-windows10.0.19041.0`, x64 only; ARM64 is not supported) binds the implementation
  directly. Anything older than .NET 10, or a Windows TFM below Windows 10.0.19041.0, fails the build with
  `PCC0001`; a non-x64 (ARM64 or x86) Windows consumer fails with `PCC0002`; and without the packages' MSBuild defaults a
  stale `WindowsSdkPackageVersion` fails with `CS1705`.
- This package supplies the `buildTransitive` defaults for `WindowsSdkPackageVersion` and
  `PlatformTarget` that every module package inherits, and (for a platform-neutral consumer on a Windows
  build host) copies the Windows implementation payload next to the output. The full contract, the error
  reference and the `EnableWindowsTargeting` workaround for non-Windows CI agents are in the
  [consumer requirements](https://github.com/purview-dev/containers/blob/main/docs/wiki/Consumer-Requirements.md).
- Verify the host with `wsl --version` and `wslc version`. The library never installs or updates WSL
  itself; `WslContainerRuntime.GetInfoAsync()` reports what is missing and how to fix it.

## Quick start

```csharp
using Purview.Containers;
using Purview.Containers.Wsl;
using Purview.Containers.Waiting;

await using var container = new ContainerBuilder()
    .WithImage("docker.io/library/redis:latest")
    .WithPortBinding(6379, assignRandomHostPort: true)
    .WithWaitStrategy(Wait.ForTcpPort(6379))
    .Build();

await container.StartAsync();

ushort port = container.GetMappedPublicPort(6379);
```

`Build()` snapshots the accumulated builder state into an immutable configuration and validates it, so
invalid images, ports and mounts fail during configuration rather than at pull time.

## Builder surface

| Member | Purpose |
| -- | -- |
| `WithImage(string)`, `WithImage(Image)`, `WithTag(string)` | Image reference; parsed and validated eagerly (`Image.Parse`). |
| `WithName`, `WithHostname`, `WithDomainName` | Container identity. Names are generated uniquely when unset. |
| `WithEnvironment(string, string)`, `WithEnvironment(IReadOnlyDictionary<string, string>)` | Init-process environment. |
| `WithCommand(params string[])`, `WithWorkingDirectory` | Init-process argv (no shell) and working directory. |
| `WithEntrypoint`, `WithUser`, `WithLabel` | Init-process overrides and non-secret metadata (CLI creation). |
| `WithNetwork`, `WithNetworkAliases`, `WithReuse` | Managed network attachment/DNS aliases (managed SDK) and explicit session-scoped reuse. |
| `WithCapabilityAdd`, `WithCapabilityDrop` | Linux capabilities added to or dropped from the container; passed unchanged to WSLC or Docker. |
| `WithResourceMapping` | Pre-start file/directory copy, including empty directories. |
| `WithExecTimeout`, `WithStopTimeout`, `WithCleanupTimeout`, `WithOperationTimeout` | Positive finite managed deadlines. |
| `WithPortBinding(ushort, bool assignRandomHostPort)`, `WithPortBinding(ushort, ushort hostPort, ...)`, `WithPortBinding(PortBinding)` | Host port mappings; random host ports use native `windowsPort=0` allocation. |
| `WithBindMount(string hostPath, string containerPath, bool readOnly = false)` | Bind-mount a Windows directory. |
| `WithVolumeMount(string name, string containerPath, bool readOnly = false)` | Named volume on the session VHD. |
| `WithNetworkMode`, `WithPrivileged`, `WithGPU`, `WithAutoRemove`, `WithCleanUp`, `WithPullPolicy`, `WithStartupTimeout`, `WithWaitStrategy`, `WithRegistryCredentials`, `WithRuntime` | Runtime behaviour and readiness. |

## Container API

Both backends expose `CopyAsync`, `ReadFileAsync`, `WaitForExitAsync`, `Wait.ForExitCode`,
`CreateNetworkAsync` and `BuildImageAsync`, plus explicit `DeleteAsync`. WSLC reuse via
`WithName(...).WithReuse()` is session-scoped, not cross-process. Dispose containers before owned
networks/images. The defaults are five minutes for total startup, one minute for exec/exit waits and
copy/read/log snapshots, 15 seconds for stop and 30 seconds for cleanup; fluent timeout overrides
are available. Exec/stop cancellation is propagated, not returned as a successful result.

Synchronous native SDK calls cannot be interrupted safely. Managed waits and CLI processes are
bounded, but a blocked native call can outlive cancellation. CLI creation currently rejects privileged
mode combined with CLI-only features and multi-line environment values. See
[capabilities and cancellation](https://github.com/purview-dev/containers/blob/main/docs/wiki/guide/Backend-Capabilities.md).

`IContainer` (and `WslContainer`) exposes `StartAsync`, `StopAsync`, `ExecAsync`, `GetMappedPublicPort`,
`GetMappedPublicPorts`, `GetLogsAsync(LogOutput?)` and a tailing `IAsyncEnumerable<ContainerLogEntry>`
`GetLogsAsync(CancellationToken)`. `Id`, `Name`, `State` and `Image` describe the running container.
`DisposeAsync` normally stops and deletes the container; reusable containers and containers built with
`WithCleanUp(false)` are stopped and retained. It is
idempotent and never terminates the shared session.
Stopping signals the init process with SIGTERM, waits up to 10 seconds, then escalates to SIGKILL
with a further 5-second exit wait. The grace period uses managed polling rather than the native
blocking `Container.Stop` call and does not hold up other containers' session operations.

## Wait strategies

`Wait` composes readiness checks that run inside `StartAsync`:

| Factory | Ready when |
| -- | -- |
| `Wait.ForContainerRunning()` | The init process is running (started, not necessarily a ready service). |
| `Wait.ForExitCode(expected)` | A one-shot init process exits with the expected code; a mismatch fails immediately. |
| `Wait.ForTcpPort(port)` | A TCP connection to the mapped host port succeeds. |
| `Wait.ForHttp(path)` | An HTTP(S) request succeeds; configure `ForPort`, `ForStatusCode`, `ForHeader`, `AllowInsecureTls`. |
| `Wait.ForLogMessage(string)` / `Wait.ForLogMessage(Regex)` | Accumulated init-process output matches. |
| `Wait.ForCommand(params string[])` | A command executed in the container exits with the expected code. |
| `Wait.ForCustom(predicate)` | An arbitrary predicate returns `true`. |
| `Wait.ForAll(...)` / `Wait.ForAny(...)` | All / any contained strategy succeeds. |

Every strategy supports `.WithTimeout(...)`, `.WithInterval(...)` and `.WithRetries(...)`. The default
timeout is the container's `StartupTimeout` (5 minutes total). Strategy exhaustion throws
`ContainerTimeoutException`; caller cancellation or the overall startup deadline throws
`OperationCanceledException`. Diagnostics include a bounded log tail that can contain application
secrets: do not publish it indiscriminately.

## Runtime, sessions and storage

`WslContainerRuntime.Instance` owns a single lazily started, process-wide WSLC session named
`wslc-{pid}-{random8}`. Images are **shared by default** (`StorageMode.Shared`): every session uses
`%LOCALAPPDATA%\Purview\WslContainers\images`, so images are pulled once and reused across process runs.
A session exclusively locks its `storage.vhdx`; when a concurrent process holds the default shared store the
runtime verifies the store once and transparently falls back to an isolated per-process store (removed when
that session terminates).

To place the image store somewhere other than the local profile, set the process-wide override
`PURVIEW_CONTAINERS_STORAGE_PATH` (the pre-rename `WSL_CONTAINERS_STORAGE_PATH` is still honoured as a
fallback), or configure the backend in code:

```csharp
ContainerBackends.Use(new WslContainerBackend(WslContainerRuntimeOptions.Default with
{
    StoragePath = @"D:\wslc-images",
    StorageMode = StorageMode.Shared,
}));
```

The full `WslContainerRuntimeOptions` set (CPU, memory, GPU, session name, `StoragePath`, `StorageMode`,
timeout, `CleanUpVolumesOnTerminate`, `HostLoopback`) is honoured on both a platform-neutral
(`net10.0`/`net11.0`) consumer — where the facade forwards it to the Windows build at run time — and a
Windows target framework, where the Windows build applies it directly. `HostLoopback` is the optional
hostname containers use to reach services listening on the Windows host loopback interface; it is
session-wide and requires WSL 3.1.0 or later.

Named volumes live on the session and are **retained by default**, matching Docker/Testcontainers. Set
`ContainerCleanup.CleanUpVolumesOnExit = true`, or set `PURVIEW_CONTAINERS_CLEAN_VOLUMES=true` before the
first container is created, to delete every volume the session recorded when it terminates. The
WSLC-specific `WslContainerRuntimeOptions.CleanUpVolumesOnTerminate` overrides that shared switch with
`true`/`false`; leave it `null` to use the shared value. `IContainerBackend.CleanUpAsync()` (and
`ContainerBackends.CleanUpAsync()`) performs the same cleanup explicitly. That makes a test run leave no
session volume state behind; the shared image store and host bind mounts are never touched. Containers are
deleted first, then the volumes.

The Microsoft types (`Session`, `Container`, `Process`, …) stay behind the public interfaces; the only escape
hatch is the opt-in accessor for `Inspect()` and raw handles.

## Diagnostics

`System.Diagnostics.ActivitySource("Purview.Containers")` emits session, pull, container lifecycle, exec
and wait spans. Credentials and other sensitive values are wrapped in `Secret` and redacted from `ToString()`
and their formatted diagnostics. Application logs are not automatically secret-safe; CLI failures omit
raw command/build output.

## Documentation

See the [project wiki](https://github.com/purview-dev/containers/blob/main/docs/wiki/Home.md):
[Getting Started](https://github.com/purview-dev/containers/blob/main/docs/wiki/Getting-Started.md),
[Architecture](https://github.com/purview-dev/containers/blob/main/docs/wiki/contributing/Architecture.md),
[Lifecycle](https://github.com/purview-dev/containers/blob/main/docs/wiki/guide/Lifecycle.md),
[Networking](https://github.com/purview-dev/containers/blob/main/docs/wiki/guide/Networking.md) and
[Wait Strategies](https://github.com/purview-dev/containers/blob/main/docs/wiki/guide/Wait-Strategies.md).
Ready-made service modules ship as `Purview.Containers.PostgreSql`, `Redis`, `MsSql`, `RabbitMq`,
`Azurite`, `Nats`, `MySql` and `AzureKeyVaultEmulator`.
