# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## What this is

An MCP server (stdio, JSON-RPC) that exposes ILSpy (`ICSharpCode.Decompiler`) decompilation and structural analysis of .NET assemblies as MCP tools. It is packaged as a .NET global tool (`ILSpyMcp.Server`, command `ilspy-mcp`).

## Commands

The repo root holds both `ILSpy.Mcp.sln` and `ILSpy.Mcp.csproj`, so commands without a target are ambiguous. Always name the target.

```bash
dotnet build ILSpy.Mcp.sln                       # build server + tests
dotnet test --project Tests/ILSpy.Mcp.Tests.csproj                                               # run all tests
dotnet test --project Tests/ILSpy.Mcp.Tests.csproj --filter-class "*.ToolsIntegrationTests"           # one class
dotnet test --project Tests/ILSpy.Mcp.Tests.csproj --filter-method "*.ToolsIntegrationTests.<Method>" # one test
dotnet test --project Tests/ILSpy.Mcp.Tests.csproj --coverlet                                         # with coverage (into TestResults/)
dotnet run --project ILSpy.Mcp.csproj            # run the server (speaks MCP on stdin/stdout)
dotnet build ILSpy.Mcp.csproj -c Release                       # also creates bin/Release/ILSpyMcp.Server.<version>.nupkg (GeneratePackageOnBuild)
dotnet tool install -g --add-source ./bin/Release ILSpyMcp.Server   # try a local package
```

- Both projects target `net11.0` (C# 15) with `RollForward=LatestMajor`, so they also run on newer runtimes.
- Tests use xUnit v3 on Microsoft.Testing.Platform (MTP), enabled by `global.json`. VSTest syntax such as `--filter "FullyQualifiedName~…"` or `dotnet test <path>` without `--project` no longer works.
- The main csproj sits at the repo root and excludes `Tests/**` from compilation. Keep new server code outside `Tests/`.
- There is no linter or formatter configured.

## Architecture

The code follows a hexagonal (ports and adapters) layout, described in ARCHITECTURE.md. A request flows through these layers:

`Transport/Mcp/Tools/*Tool` → `Application/UseCases/*UseCase` → `Domain/Services/IDecompilerService` → `Infrastructure/Decompiler/ILSpyDecompilerService`

- **Tools** (`[McpServerToolType]` / `[McpServerTool(Name = "snake_case")]`) are thin. Each one calls a single use case and maps exceptions to `McpToolException` with stable string codes: `TYPE_NOT_FOUND`, `METHOD_NOT_FOUND`, `ASSEMBLY_LOAD_FAILED`, `TIMEOUT`, `CANCELLED` and `INTERNAL_ERROR`. These codes are a public contract. `McpToolException` must stay derived from `McpException`: the SDK replaces the message of any other exception with a generic "An error occurred invoking …", so the client would see neither code nor message. Its message is sent to the client as `CODE: message`, so it must never include inner-exception details. The `[Description]` text on tools and parameters is the prompt the LLM client sees, so treat it as API surface.
- **Type names:** every type lookup goes through `ResolveType` in `ILSpyDecompilerService`. It accepts the reflection name (`` Ns.Outer`1+Inner ``), which `list_assembly_types` and `analyze_assembly` print, and also the display name (`Ns.Outer.Inner`) when exactly one type has it. Any name a tool prints must resolve when passed back to another tool.
- **Use cases** validate input by building the domain value objects `AssemblyPath.Create` and `TypeName.Create` (these check that the file exists and has a .dll/.exe extension). They wrap work in `ITimeoutService.CreateLinkedTimeout` and turn the results into the text that is returned. An `OperationCanceledException` becomes a `TimeoutException` unless the caller's own token was cancelled. `FileNotFoundException` and `ArgumentException` become `AssemblyLoadException`.
- **`ILSpyDecompilerService`** holds the only real state. It keeps a **process-wide static** LRU cache (16 entries) of `PEFile` + `CSharpDecompiler` per assembly path. The cache is invalidated when the file's last-write time changes, checked at most every 5 s. Each cache entry has a `SemaphoreSlim(1,1)` because `CSharpDecompiler` is not thread-safe, so every call on an entry must acquire it. Files are opened with `FileShare.ReadWrite | FileShare.Delete` so the server never locks a user's build output. The service is registered as scoped but shares the static cache.
- **Logging must go to stderr.** stdout carries the MCP protocol. `Program.cs` sets `LogToStandardErrorThreshold = Trace` and disables config reload-on-change.
- `ILSpyOptions` (section `ILSpy` in appsettings.json, overridable with env vars like `ILSpy__DefaultTimeoutSeconds`). Only `DefaultTimeoutSeconds` is used in code today. `MaxDecompilationSize` and `MaxConcurrentOperations` are documented but not enforced.

### Adding a tool

1. Add a use case in `Application/UseCases/` and a tool in `Transport/Mcp/Tools/`, copying the exception-mapping pattern from an existing tool.
2. Register both in `Program.cs`.
3. Also register both in the hand-written DI setup in the test class constructors that need them (`ToolsIntegrationTests` and `TruncationTests` register every tool; `BugFindingTests` registers a subset). The tests don't reuse `Program.cs`.
4. Update the tool tables in README.md and MCP.md (including Cursor's `autoApprove` list).
5. Document the tool in `Skills/decompile-dotnet/SKILL.md`. `SkillsTests` fails if any tool isn't mentioned there.

### MCP skills

`Skills/<skill-name>/` holds skills published through the MCP Skills extension (SEP-2640, `io.modelcontextprotocol/skills`). The files are embedded in the assembly (see the csproj), and `Transport/Mcp/Skills/ServerSkills.cs` turns each folder into an `McpServerSkillPackage`. That class also supplies the server instructions, which point clients without skills support at `skill://decompile-dotnet/SKILL.md`.
- A skill's folder name must equal its frontmatter `name`. Names use lowercase letters, digits and hyphens, at most 64 characters. Descriptions are at most 1024 characters. `SKILL.md` stays under 500 lines.
- The SDK computes the manifest digests from the served bytes and throws at startup on invalid frontmatter. Its frontmatter reader supports only a subset of YAML, so keep frontmatter to plain `key: value` lines.
- The Skills API is experimental in the SDK (`MCPEXP005`), so suppress that warning locally with `#pragma` and not project-wide.
- Keep the skill truthful about tool behavior, including limits such as the 200-result search cap. AI clients follow it literally.

## Tests

- xUnit v3 + FluentAssertions. The xunit analyzers require passing `TestContext.Current.CancellationToken` to calls that accept a token (xUnit1051). These are integration tests: they resolve tools from DI and run them against real framework assemblies found via `RuntimeEnvironment.GetRuntimeDirectory()` (`System.Collections.dll`, falling back to others). There are no fixture assemblies in the repo, so the assertions depend on whatever runtime the tests run on.
- `TruncationTests` assert that list and search output is **never** truncated (no "... and N more" style messages). Keep it that way.
- `Benchmark.cs` and `BottleneckBenchmark.cs` are `[Fact(Skip = "Manual benchmark")]`. To run one, remove the Skip locally and run it with `--filter-method` and `--output detailed` so the `ITestOutputHelper` timings show.
