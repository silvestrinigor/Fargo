namespace Fargo.Web.Chat;

/// <summary>
/// Decides which MCP tools the assistant may use. Only read tools are considered safe by default; anything else is
/// treated as a write and withheld unless write tools are explicitly enabled, so a misconfigured allow-list cannot
/// expose a mutating tool.
/// </summary>
public static class ChatToolPolicy
{
    /// <summary>
    /// A tool is read-only when its name marks it as a list or get operation (the Fargo MCP read tools). Anything
    /// else is treated as a write, so the default is to deny.
    /// </summary>
    public static bool IsReadOnly(string toolName)
    {
        var name = toolName ?? string.Empty;

        return name.Contains("_list", StringComparison.OrdinalIgnoreCase)
            || name.Contains("_get", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsAllowed(string toolName, IReadOnlyCollection<string> allowList, bool allowWriteTools)
        => allowList.Contains(toolName) && (allowWriteTools || IsReadOnly(toolName));
}
