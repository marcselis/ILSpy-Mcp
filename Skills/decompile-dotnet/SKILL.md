---
name: decompile-dotnet
description: Inspect and decompile compiled .NET assemblies (.dll/.exe) with the ILSpy MCP server's tools - locate the assembly, discover its types, read member signatures and decompile types or methods back to C#. Use when you need to know how a NuGet package, the .NET framework or another library behaves and its source or documentation is not at hand, when debugging into library code, or when checking which API a binary really exposes.
---

# Decompiling .NET assemblies with ILSpy MCP

This server reads compiled .NET assemblies and turns them back into C#. All tools are read-only.
Every tool takes `assemblyPath`: the path to a `.dll` or `.exe` file. Use an **absolute** path,
because a relative path is resolved against the server's working directory, not yours.

## Workflow: narrow down before you decompile

Decompiled code is long, and it fills your context quickly. Work from the outside in:

1. **Find the assembly** (see below).
2. **Discover what it contains**: `analyze_assembly` for an overview, or `list_assembly_types`
   with a `namespaceFilter` to list types. If you know the operation but not the type, use
   `search_members_by_name` (for example `searchTerm: "Serialize"`).
3. **Read the API surface**: `get_type_members` lists a type's signatures without method bodies.
   `find_type_hierarchy` shows its base classes and interfaces, and `find_extension_methods` finds
   extension methods for it.
4. **Decompile only what you need**: `decompile_method` for one method, and `decompile_type`
   only when you need the whole type, such as its fields, constructors and how its methods
   interact.

## Finding the assembly

- **NuGet packages**: the global packages folder, `~/.nuget/packages/<package id in lowercase>/<version>/`
  (on Windows `%USERPROFILE%\.nuget\packages\...`). Use the DLL under `lib/<target framework>/`.
  Pick the target framework closest to the project's.
- **The project's own output and copied dependencies**: `bin/<Configuration>/<target framework>/`.
- **The .NET runtime**: run `dotnet --list-runtimes`. The assemblies are in
  `<root>/shared/Microsoft.NETCore.App/<version>/`, and ASP.NET Core's in `Microsoft.AspNetCore.App/<version>/`.
- **Avoid reference assemblies**: these are the `ref/` folders in NuGet packages and the
  `packs/*.Ref/` folders of the SDK. They contain signatures only, so every method body
  decompiles as empty `{ }`. If bodies come back empty, find the implementation assembly
  under `lib/` or `shared/`.

## Type names

- Pass a namespace-qualified name: `System.Text.Json.JsonSerializer`.
- `list_assembly_types` and `analyze_assembly` print exact .NET names, which always work.
  Generic types end in a backtick and the type-parameter count, and nested types are joined
  with `+`, as in ``System.Collections.Generic.Dictionary`2+Enumerator``.
- The dotted form without the backtick suffix (`System.Collections.Generic.Dictionary.Enumerator`)
  also works when exactly one type has that name. If several do, the error lists the exact
  names to choose from.
- Method names are exact and **case-sensitive** (`Push`, not `push`). `decompile_method`
  returns every overload, each one under an `// Overload with N parameter(s)` header.
  Constructors aren't in `get_type_members` or `search_members_by_name`, so use
  `decompile_type` to see them.

## Tools

| Tool | Returns | Notes |
|------|---------|-------|
| `analyze_assembly` | Total type count, public type count per namespace, and up to 100 public types | Start here for an unfamiliar library. Its "Public Types" line counts the listed types, so it never exceeds 100. Add up the namespace counts for the real total. |
| `list_assembly_types` | Every type (public, internal, nested and compiler-generated), sorted, with its kind | `namespaceFilter` is a case-insensitive substring match. |
| `search_members_by_name` | Methods, properties, fields and events whose name contains `searchTerm`, grouped by type | Case-insensitive. Searches **public types only**. `memberKind` can be `method`, `property`, `field` or `event`. Stops after **200 results** without a warning, so use a narrower term if you hit exactly 200. |
| `get_type_members` | Signatures of all methods, properties, fields and events, of any accessibility | No bodies and no constructors. The cheapest way to learn a type's API. |
| `find_type_hierarchy` | Direct base class and implemented interfaces | Doesn't list derived types. To find those, search `list_assembly_types` output or decompile candidates. |
| `find_extension_methods` | Extension methods in the assembly's public static classes whose first parameter matches `targetTypeName` | Matching is by name. Extensions declared on a base type or an interface (for example `IEnumerable<T>`) only show up if you search for that type. |
| `decompile_method` | C# source for every overload of one method | |
| `decompile_type` | C# source for a whole type | Can be very long. The output isn't truncated. |

The optional `query` parameter on `analyze_assembly`, `decompile_type` and `decompile_method`
doesn't change the output, so you can leave it out.

## Reading the output

- The output is reconstructed C#, not the original source. Local variable names may be
  generated, `async` methods, iterators and lambdas are rebuilt from compiler-generated
  types, and comments don't survive compilation.
- Compiler-generated types (names containing `<`, such as `<PrivateImplementationDetails>` or
  `Outer+<>c`) don't decompile to code of their own. Decompile the type or method that uses
  them instead.
- The server caches each assembly it opens. If you rebuild an assembly, the next call picks up
  the new file within about 5 seconds.

## Errors

Errors start with a stable code:

| Code | Meaning and what to do |
|------|------------------------|
| `TYPE_NOT_FOUND` | Check the name against `list_assembly_types`. The type may live in another assembly, or the name may be ambiguous (the message then lists the exact names). |
| `METHOD_NOT_FOUND` | Check the spelling and case against `get_type_members`. |
| `ASSEMBLY_LOAD_FAILED` | The file doesn't exist, isn't a `.dll`/`.exe`, or isn't a .NET assembly. Native DLLs can't be decompiled. |
| `TIMEOUT` | The operation exceeded the server's time limit (30 seconds by default). Ask for less, for example one method instead of a whole type. |
| `CANCELLED` | The request was cancelled. |
| `INTERNAL_ERROR` | Unexpected failure. Try a smaller request or another assembly. |
