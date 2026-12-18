#pragma warning disable MCPEXP005 // The MCP Skills extension API is experimental in the SDK
using System.Reflection;
using System.Text.RegularExpressions;
using FluentAssertions;
using ILSpy.Mcp.Transport.Mcp.Skills;
using ModelContextProtocol.Server;
using Xunit;

namespace ILSpy.Mcp.Tests;

/// <summary>
/// Tests for the skills published through the MCP Skills extension (io.modelcontextprotocol/skills).
/// </summary>
public class SkillsTests
{
    [Fact]
    public void CreatePackages_ShouldPublishTheDecompileSkill()
    {
        var packages = ServerSkills.CreatePackages();

        packages.Should().ContainSingle();
        var skill = packages[0].Skill.ProtocolSkill!;
        skill.Name.Should().Be(ServerSkills.DecompileSkillName);
        skill.Uri.Should().Be(ServerSkills.DecompileSkillUri);
    }

    [Fact]
    public void EverySkill_ShouldFollowTheAgentSkillsFormat()
    {
        foreach (var package in ServerSkills.CreatePackages())
        {
            var skill = package.Skill.ProtocolSkill!;

            // agentskills.io: 1-64 chars, lowercase letters, digits and single hyphens, no leading/trailing hyphen
            skill.Name.Should().MatchRegex("^[a-z0-9]+(-[a-z0-9]+)*$");
            skill.Name!.Length.Should().BeInRange(1, 64);
            // SEP-2640: the URI segment before /SKILL.md equals the name
            skill.Uri.Should().Be($"skill://{skill.Name}/SKILL.md");
            // agentskills.io: description 1-1024 chars
            skill.Description.Should().NotBeNullOrWhiteSpace();
            skill.Description!.Length.Should().BeLessThanOrEqualTo(1024);
        }
    }

    [Fact]
    public void DecompileSkill_ShouldDocumentEveryTool()
    {
        var skillText = ReadEmbeddedSkillFile("Skills/decompile-dotnet/SKILL.md");

        var toolNames = typeof(ServerSkills).Assembly.GetTypes()
            .SelectMany(t => t.GetMethods())
            .Select(m => m.GetCustomAttribute<McpServerToolAttribute>()?.Name)
            .OfType<string>()
            .ToList();

        toolNames.Should().NotBeEmpty();
        foreach (var tool in toolNames)
        {
            skillText.Should().Contain($"`{tool}`", $"the skill should explain the '{tool}' tool");
        }
    }

    [Fact]
    public void DecompileSkill_ShouldStayWithinTheRecommendedSize()
    {
        // agentskills.io recommends keeping SKILL.md under 500 lines
        var skillText = ReadEmbeddedSkillFile("Skills/decompile-dotnet/SKILL.md");

        skillText.Split('\n').Length.Should().BeLessThan(500);
    }

    [Fact]
    public void ServerInstructions_ShouldPointClientsWithoutSkillsSupportAtTheSkill()
    {
        ServerSkills.Instructions.Should().Contain(ServerSkills.DecompileSkillUri);
        ServerSkills.Instructions.Should().Contain("resources/read");
    }

    private static string ReadEmbeddedSkillFile(string logicalName)
    {
        var assembly = typeof(ServerSkills).Assembly;
        var resource = assembly.GetManifestResourceNames().Single(n => n.Replace('\\', '/') == logicalName);
        using var stream = assembly.GetManifestResourceStream(resource)!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
