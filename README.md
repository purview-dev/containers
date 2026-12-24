# Purview.Containers

[![NuGet version](https://img.shields.io/nuget/v/Purview.Containers.svg)](https://www.nuget.org/packages/Purview.Containers)
[![Release](https://github.com/purview-dev/containers/actions/workflows/release.yml/badge.svg)](https://github.com/purview-dev/containers/actions/workflows/release.yml)

A Testcontainers-style library for .NET that runs throwaway Linux containers for integration testing — on **Microsoft WSL Containers (WSLC)** with no Docker installation, or on **Docker** through Testcontainers.

> **Two backends, one API — one reference.** Containers are created through the backend-neutral
> `Purview.Containers.Core` abstractions, so the same test suite runs on **WSL Containers**
> (`Purview.Containers.Wsl`) or **Docker** (`Purview.Containers.Docker`, driven by Testcontainers). Add the
> umbrella package `Purview.Containers` to a plain `net10.0` or `net11.0` project — no Windows target
> framework needed — and it brings the abstractions plus both backends, gets WSLC on a Windows developer
> machine and Docker on a Linux CI runner **without changing a line of test code or configuration**, and can
> be pinned with `PURVIEW_CONTAINERS_BACKEND`. The `Purview.Containers.Wsl` package is multi-target: its
> `net10.0` and `net11.0` facades load the WSLC implementation at run time on Windows and report `wsl` as
> unavailable everywhere else.
>
> **[Using it in your tests (auto)](docs/wiki/Using-in-Your-Tests.md)** — the copy-paste zero-config shape.
>
> **[Backends: WSLC or Docker](docs/wiki/Backends.md)** — comparison, side-by-side project setup, CI
> example and troubleshooting.

The WSLC backend uses `Microsoft.WSL.Containers` 3.1.0 for lifecycle, images, named networks and aliases,
Linux capabilities and session host-loopback support, with a bounded `wslc` CLI fallback only for
entrypoint/user/labels, reuse, resource copy and image builds. It requires no Docker installation. The
Docker backend is built on [Testcontainers for .NET](https://dotnet.testcontainers.org/).

Both backends expose file copy/read, one-shot exit waits, managed bridge networks/aliases, Linux
capabilities (`WithCapabilityAdd`/`WithCapabilityDrop`) and Dockerfile builds through the same contract;
WSLC additionally offers session host loopback. Startup has a five-minute total budget; exec defaults
to one minute, stop to 15 seconds and cleanup to 30 seconds, all configurable. Cancellation is
propagated; synchronous native WSLC calls cannot be forcibly interrupted. Disposal follows
Testcontainers' `WithCleanUp`: containers are removed by default, `.WithCleanUp(false)` retains them
for inspection, and `.WithAutoRemove()` is opted into separately. See
[Capabilities and Cancellation](docs/wiki/guide/Backend-Capabilities.md) for APIs, ownership and limits.

**Features.** Backend-neutral abstractions, two backends (WSL Containers and Docker), wait
strategies, the `Image`/`Tag` parser, registry auth, observability, hardening, and **nine service
modules** (PostgreSQL, Redis, SQL Server, RabbitMQ, Azurite, NATS, MySQL, Azure Key Vault Emulator, Azure
Service Bus Emulator). On WSLC, **images are shared by default** (`StorageMode.Shared`): sessions reuse a
stable image store (`%LOCALAPPDATA%\Purview\WslContainers\images`) so images are pulled once, not per
session; `StorageMode.PerSession` provides isolation. Move the store with
`PURVIEW_CONTAINERS_STORAGE_PATH` or `WslContainerRuntimeOptions.StoragePath`. Named volumes are retained
by default; set `PURVIEW_CONTAINERS_CLEAN_VOLUMES=true` (or `ContainerCleanup.CleanUpVolumesOnExit`) to
delete the volumes the library created when the process or session ends. Runnable samples live in
`samples/getting-started`.

**Documentation:** [Containers documentation](https://purview.dev/docs/containers/)

## Prerequisites

### Standalone bind sharing and Aspire

`Purview.Containers.Environment` resolves bind paths for Docker-compatible CLI consumers without
referencing the umbrella package, Testcontainers or WSLC. It verifies native paths, running WSL
translations and explicit shared-remote mappings against the daemon using two-way file markers.
`Purview.Containers.Aspire` adds opt-in `builder.AddContainerEnvironment()` integration for any
Aspire AppHost. Both target `net10.0` and `net11.0`; the adapter requires Aspire 17.0.0 or later.
These are separate from the existing Docker backend's automatic WSL2 path handling.
Docker Engine inside a WSL distribution is not Microsoft WSL Containers.
See the [environment package guide](src/src/Environment/Sdk/README.md) and
[Aspire adapter guide](src/src/Aspire/Sdk/README.md) for setup, permissions and remote-host limits.

### Container backends

Pick a backend — see [Backends: WSLC or Docker](docs/wiki/Backends.md) for the comparison — or skip the
choice: reference the umbrella `Purview.Containers` and it brings the abstractions plus both backends,
selecting WSLC on Windows and Docker elsewhere automatically. Pick a single backend below only when you
want to fix the runtime.

**WSL Containers backend**

- An **x64** Windows host where WSL 2 runs (Windows 11, Windows 10 version 2004 or later, or Windows
  Server 2025) with virtualisation enabled and **WSL 3.1.0 or later**: `wsl --install --no-distribution`,
  then `wsl --update --pre-release` while 3.1.0 is on the pre-release channel. ARM64 is not supported. The
  full list is in
  [Host requirements](docs/wiki/Consumer-Requirements.md#host-requirements-wsl-containers-backend).
- A consuming project that is **.NET 10 or .NET 11** (.NET 8 and .NET 9 are not supported). A
  platform-neutral `net10.0` or `net11.0` project binds the portable facade and gets automatic
  WSLC-or-Docker selection; a Windows target framework (`net10.0-windows10.0.19041.0` or
  `net11.0-windows10.0.19041.0`, x64 only) binds the matching implementation directly. The
  `Purview.Containers.Wsl` package ships MSBuild defaults for the supporting settings.

**Docker backend**

- Any reachable Docker daemon, and a `net10.0` or `net11.0` project on any platform.
- Windows bind mounts are translated automatically for a verified local Docker Engine inside WSL2;
  no consumer path setting is needed. See [WSL2 bind mounts](docs/wiki/Backends.md#windows-bind-mounts-with-docker-engine-in-wsl2).

.NET SDK 11 is required to build this repository (it pins `11.0.100`); the .NET 10 or .NET 11 SDK is
enough for a consumer.

Verify:

```powershell
wsl --version     # WSL 3.1.0 or later (run 'wsl --update --pre-release' if older; 3.1.0 is pre-release today)
wslc version      # ships with WSL (%ProgramFiles%\WSL\wslc.exe); e.g. 3.1.0.0
```

```bash
docker info       # a Docker daemon the tests can reach
```

The library reports missing prerequisites via `WslContainerRuntime.GetInfoAsync()` (WSLC) or
`DockerContainerBackend.GetInfoAsync()` (Docker); it never installs a runtime on its own.

The full consumer contract, the exact errors raised when it is not met, and the `EnableWindowsTargeting`
workaround for non-Windows CI agents are documented in
[Consumer Requirements](docs/wiki/Consumer-Requirements.md).

## Target developer experience

The generic container API below is **implemented and working** — and the identical code runs on either
backend (see [Backends: WSLC or Docker](docs/wiki/Backends.md)):

```csharp
await using var container = new ContainerBuilder()
    .WithImage("docker.io/library/redis:latest")
    .WithPortBinding(6379, assignRandomHostPort: true)
    .WithWaitStrategy(Wait.ForTcpPort(6379))
    .Build();

await container.StartAsync();
int port = container.GetMappedPublicPort(6379);
```

PostgreSQL:

```csharp
await using var postgres = new PostgreSqlBuilder()
    .WithDatabase("integration")
    .WithUsername("postgres")
    .WithPassword("postgres")
    .Build();

await postgres.StartAsync();

await using var connection = new NpgsqlConnection(postgres.GetConnectionString());
await connection.OpenAsync();
```

SQL Server / Redis / RabbitMQ:

```csharp
await using var sqlServer = new MsSqlBuilder().WithPassword("SomeStrong!Password1").AcceptLicense().Build();
await sqlServer.StartAsync();
string sqlConn = sqlServer.GetConnectionString();

await using var redis = new RedisBuilder().Build();
await redis.StartAsync();
string redisConn = redis.GetConnectionString();

await using var rabbitMq = new RabbitMqBuilder().WithUsername("guest").WithPassword("guest").Build();
await rabbitMq.StartAsync();
string amqp = rabbitMq.GetConnectionString();
```

## Key design decisions

| Decision | Evidence |
| --- | --- |
| One shared process-wide session, shared storage path | the image store is keyed by storage path; session start is ~20 ms; concurrent sessions cannot share the VHD, so the runtime falls back to an isolated store |
| Unique session names `purview-{pid}-{rand}` | session names are machine-reserved |
| Default `NetworkingMode = Bridged` | port mappings require Bridged; the default is `none` |
| Random host ports via native `windowsPort=0` | race-free random assignment |
| Serialize session/container lifecycle ops | a concurrent `Start` can race (`0x8000FFFF`) |
| No Ryuk-style reaper needed | `Session.Dispose()` frees the session; orphans block only their own name |
| No container-name DNS on the default bridge | managed networks provide alias DNS; the default bridge does not |
| `Image`/`WithTag` fail fast | invalid images/tags rejected at configuration time, never at pull time |

## Repository layout

```text
src/
  Containers.slnx    canonical solution (restore, build, test, pack)
  src/
    Core/         backend-neutral abstractions (Purview.Containers.Core)
    Wsl/          WSL Containers backend (Purview.Containers.Wsl)
    Docker/       Docker backend (Purview.Containers.Docker)
    Environment/  standalone verified CLI bind sharing (no backend dependencies)
    Aspire/       optional Aspire adapter over Environment
    Containers/   umbrella package (Purview.Containers): Core + both backends
    PostgreSql/   Redis/    MsSql/    MySql/
    RabbitMq/     Azurite/  Nats/     AzureKeyVaultEmulator/
    AzureServiceBusEmulator/                                  service modules
  tests/          TUnit unit + integration projects (WSLC and Docker suites)
samples/
  getting-started/    runnable samples (WslSample, DockerSample, AutoSample)
docs/
  wiki/               project wiki (mkdocs.yml -> docs_dir: docs/wiki)
    index.md  Home.md  _Sidebar.md  Getting-Started.md  Using-in-Your-Tests.md
    Backends.md  Consumer-Requirements.md  Architecture.md  Lifecycle.md
    Networking.md  Wait-Strategies.md  Modules.md  Testing.md  Packaging.md
    Release-Flow.md  Contributing.md  Contributing-Modules.md
```

## Documentation

The project documentation lives in [`docs/wiki`](docs/wiki/Home.md) and is published as a MkDocs site
(`mkdocs.yml`, `docs_dir: docs/wiki`, aggregated by the purview-dev website):

- [Getting Started](docs/wiki/Getting-Started.md) — prerequisites, first container, first module.
- [Backends: WSLC or Docker](docs/wiki/Backends.md) — how to choose, side-by-side project setup, CI example, troubleshooting.
- [Consumer Requirements](docs/wiki/Consumer-Requirements.md) — the target-framework contract, the `PCC0001`/`PCC0002` guards, and the CI workarounds.
- [Architecture](docs/wiki/contributing/Architecture.md) — the shared session model, concurrency and cleanup decisions.
- [Lifecycle](docs/wiki/guide/Lifecycle.md), [Networking](docs/wiki/guide/Networking.md), [Wait Strategies](docs/wiki/guide/Wait-Strategies.md).
- [Modules](docs/wiki/Modules.md) — the module contract and every shipped module.
- [Testing](docs/wiki/contributing/Testing.md) — unit vs integration categories and the serial WSLC test rule.
- [Packaging](docs/wiki/contributing/Packaging.md) and [Release Flow](docs/wiki/contributing/Release-Flow.md) — what ships and how it is released.
- [Contributing](docs/wiki/contributing/README.md) and [Contributing Modules](docs/wiki/Contributing-Modules.md).

Every package also ships its own `README.md` (from `src/src/<Project>/Sdk/README.md`), so
`dotnet add package Purview.Containers.<Module>` brings documentation specific to that package.

All nine service modules work today:

```csharp
await using var postgres = new PostgreSqlBuilder()
    .WithDatabase("tests")
    .WithUsername("postgres")
    .WithPassword("postgres")
    .Build();

await postgres.StartAsync();   // waits for pg_isready

await using var connection = new NpgsqlConnection(postgres.GetConnectionString());
await connection.OpenAsync();
```

```csharp
await using var redis = new RedisBuilder().Build();

await redis.StartAsync();      // waits for redis-cli ping

using var redisConnection = await ConnectionMultiplexer.ConnectAsync(redis.GetConnectionString());
await redisConnection.GetDatabase().ExecuteAsync("PING");
```

```csharp
await using var sqlServer = new MsSqlBuilder()
    .WithPassword("SomeStrong!Password1")
    .AcceptLicense()           // explicit EULA acceptance required
    .Build();

await sqlServer.StartAsync();  // waits for a real SQL Server connection

await using var sqlConnection = new SqlConnection(sqlServer.GetConnectionString());
await sqlConnection.OpenAsync();
```

```csharp
await using var rabbitMq = new RabbitMqBuilder()
    .WithUsername("guest")
    .WithPassword("guest")
    .Build();

await rabbitMq.StartAsync();   // waits for 'Server startup complete'

var factory = new ConnectionFactory { Uri = rabbitMq.GetAmqpEndpoint() };
using var amqp = await factory.CreateConnectionAsync();
```

```csharp
await using var azurite = new AzuriteBuilder().Build();

await azurite.StartAsync();    // waits for the blob/queue/table listeners

// Carries the well-known devstoreaccount1 key, so the Azure Storage clients authenticate as-is.
string connectionString = azurite.GetConnectionString();
Uri blob = azurite.GetBlobEndpoint();
```

```csharp
await using var keyVault = new AzureKeyVaultEmulatorBuilder().Build();

await keyVault.StartAsync();   // waits for the HTTPS listener

// Clients are already wired for the emulator (pinned certificate, emulated credential).
var secrets = keyVault.GetSecretClient();
await secrets.SetSecretAsync("mySecret", "myValue");
```

```csharp
await using var serviceBus = new AzureServiceBusEmulatorBuilder()
    .AcceptLicense()           // explicit: the emulator and SQL Server EULAs
    .Build();

await serviceBus.StartAsync(); // starts its SQL Server sidecar, then waits for GET /health

await using var client = new ServiceBusClient(serviceBus.GetConnectionString());
await client.CreateSender("queue.1").SendMessageAsync(new ServiceBusMessage("hello"));
```

## Running the tests

Every test process owns a single shared WSLC session and, by default, uses the shared image store
(`%LOCALAPPDATA%\Purview\WslContainers\images`). A WSLC session **exclusively locks its
`storage.vhdx`**, and the lock is taken lazily on the first store access — so running test assemblies
in parallel makes the losers fail with `0x80070020`:

```text
The process cannot access the file because it is being used by another process.
```

The runtime verifies the store on first use and transparently falls back to an isolated
per-process store (removed when that process's session terminates), but running test modules serially
keeps the warm shared image cache (no per-process re-pull) and is the fastest option. Test projects run
one at a time (`.config/purview-build.json` sets `Build:MaxTestParallelism` to `1`); inside a project the
container suites also cap their own parallelism so they do not stampede Testcontainers' resource reaper
or the WSLC session VM.

```powershell
just test                     # dotnet test, one test module at a time, retrying failed tests twice

# Visual Studio: Test > Options > untick "Run Tests in Parallel" (or set
# "Maximum Parallel Test Projects" to 1) before running the WSLC integration tests.
```

Failures are retried at the **test-project** level by Microsoft.Testing.Platform's retry extension: a retry
restarts the test host, so WSLC gets a fresh session. There is no per-assembly retry attribute. In CI, the
Docker suites run on every pull request, the WSLC contract suite runs on a hosted `windows-2025` runner, and
the full WSLC service-module matrix runs nightly. Set `PURVIEW_CONTAINERS_REQUIRE_BACKEND=wsl|docker` to make
a missing runtime fail instead of skip.

To watch a container start end to end, run a sample — the same code, on either backend:

```powershell
just sample-wsl               # needs WSL Containers
just sample-docker            # needs a Docker daemon
```

> The `Wsl.IntegrationTests` module starts many real containers in one session and can take several
> minutes, because WSLC serialises container operations; expect slow-test warnings while it runs.

### Verifying the consumer contract

```powershell
just verify-consumers          # pack, then build 28 throwaway consumer projects against ./artifacts
just verify-consumers -Keep    # same, keeping the generated projects for inspection
```

`just verify-consumers` asserts every claim in [Consumer Requirements](docs/wiki/Consumer-Requirements.md):
the happy path on .NET 10 and .NET 11, the shipped `buildTransitive` defaults, the `PCC0001`/`PCC0002`
guards, and the rejection of .NET 8 (the framework floor). It needs network access and is therefore a
local step rather than part of the `[Category=Unit]` pipeline filter.

## License

MIT. This project is not affiliated with, or endorsed by, the Testcontainers project or Microsoft.
