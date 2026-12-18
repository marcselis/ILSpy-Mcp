using ModelContextProtocol;

namespace ILSpy.Mcp.Transport.Mcp.Errors;

/// <summary>
/// Exception thrown by MCP tool handlers. These are part of the public contract.
/// Error codes are stable and documented for the MCP client.
/// </summary>
/// <remarks>
/// Derives from <see cref="McpException"/> because the MCP SDK only passes the message of an
/// <see cref="McpException"/> to the client; any other exception becomes a generic
/// "An error occurred invoking '...'" message. The message is therefore sent to the client
/// as "ERROR_CODE: message" and must not contain sensitive details.
/// </remarks>
public sealed class McpToolException : McpException
{
    public string ErrorCode { get; }

    public McpToolException(string errorCode, string message) : base($"{errorCode}: {message}")
    {
        ErrorCode = errorCode;
    }

    public McpToolException(string errorCode, string message, Exception innerException)
        : base($"{errorCode}: {message}", innerException)
    {
        ErrorCode = errorCode;
    }
}
