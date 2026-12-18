using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using ModelContextProtocol.Extensions.Skills;

namespace ILSpy.Mcp.Transport.Mcp.Skills;

/// <summary>
/// The skills this server publishes through the MCP Skills extension (SEP-2640,
/// <c>io.modelcontextprotocol/skills</c>).
/// </summary>
/// <remarks>
/// Skill files live in <c>Skills/&lt;skill-name&gt;/</c> and are embedded in the assembly
/// (see the csproj), so the dotnet tool serves them wherever it is installed.
/// Every subfolder becomes one skill; its folder name must equal the <c>name</c> in its SKILL.md.
/// </remarks>
[Experimental("MCPEXP005")]
public static class ServerSkills
{
    /// <summary>The usage guide for this server's tools.</summary>
    public const string DecompileSkillName = "decompile-dotnet";

    /// <summary>The resource URI of the usage guide's SKILL.md.</summary>
    public const string DecompileSkillUri = $"skill://{DecompileSkillName}/SKILL.md";

    /// <summary>Prefix of the embedded resources' logical names (set in the csproj).</summary>
    private const string ResourcePrefix = "Skills/";

    /// <summary>
    /// Server instructions. Clients send these to the model, which matters for clients that don't
    /// support the Skills extension: the spec lets a server point the agent at a skill URI here, and
    /// any client that reads resources can then read the guide with <c>resources/read</c>.
    /// </summary>
    public const string Instructions =
        "ILSpy MCP decompiles compiled .NET assemblies (.dll/.exe) back to C#. " +
        $"Before first use, load the usage guide: the skill '{DecompileSkillName}' ({DecompileSkillUri}). " +
        "If your client doesn't load MCP skills, read that URI with resources/read. " +
        "In short: pass absolute paths to implementation assemblies (NuGet lib/ folders, bin/ output or the shared runtime), " +
        "not reference assemblies (ref/), whose method bodies are empty. " +
        "Narrow down before decompiling: analyze_assembly or list_assembly_types, then get_type_members or " +
        "search_members_by_name, then decompile_method, and decompile_type only when you need a whole type.";

    /// <summary>
    /// Builds a skill package for every skill embedded in this assembly. The SDK computes each
    /// manifest (SHA-256 digests and sizes) from the bytes it serves, and throws if a SKILL.md
    /// has invalid frontmatter, so a broken skill fails at startup instead of at a client.
    /// </summary>
    public static IReadOnlyList<McpServerSkillPackage> CreatePackages()
    {
        var assembly = typeof(ServerSkills).Assembly;

        // Logical names are "Skills/<skill>/<path>"; MSBuild may use '\\' on Windows.
        var filesBySkill = assembly.GetManifestResourceNames()
            .Select(resource => (Resource: resource, Name: resource.Replace('\\', '/')))
            .Where(file => file.Name.StartsWith(ResourcePrefix, StringComparison.Ordinal))
            .Select(file => (file.Resource, Path: file.Name[ResourcePrefix.Length..]))
            .GroupBy(file => file.Path[..file.Path.IndexOf('/')], StringComparer.Ordinal)
            .OrderBy(skill => skill.Key, StringComparer.Ordinal);

        List<McpServerSkillPackage> packages = [];
        foreach (var skill in filesBySkill)
        {
            var files = skill.Select(file => McpServerSkillFile.FromText(
                file.Path[(skill.Key.Length + 1)..],
                ReadText(assembly, file.Resource),
                null));
            packages.Add(McpServerSkillPackage.Create(files));
        }

        return packages;
    }

    private static string ReadText(Assembly assembly, string resource)
    {
        using var stream = assembly.GetManifestResourceStream(resource)!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
