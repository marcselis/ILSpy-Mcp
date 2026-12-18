namespace ILSpy.Mcp.Domain.Errors;

public sealed class TypeNotFoundException : DomainException
{
    public string TypeName { get; }
    public string AssemblyPath { get; }

    public TypeNotFoundException(string typeName, string assemblyPath, string? hint = null)
        : base("TYPE_NOT_FOUND", $"Type '{typeName}' not found in assembly '{assemblyPath}'" + (hint is null ? "" : $". {hint}"))
    {
        TypeName = typeName;
        AssemblyPath = assemblyPath;
    }
}
