using Fargo.Web.Authentication;
using Fargo.Web.Common;

namespace Fargo.Web.Chat;

/// <summary>One piece of an assistant reply: plain text, or a reference to an entity the user can open.</summary>
public abstract record ChatSegment;

public sealed record TextSegment(string Text) : ChatSegment;

/// <summary>An entity the assistant mentioned, with the name it gave it.</summary>
public sealed record EntitySegment(EntityKind Kind, Guid Guid, string Name) : ChatSegment;

/// <summary>
/// Finds the entity references in an assistant reply and maps each one to its page.
/// </summary>
/// <remarks>
/// The model writes a reference as <c>{{kind:guid|Name}}</c>. Only the kinds in <see cref="Kinds"/> and a well-formed
/// GUID are accepted; anything else stays plain text. The link is never built from model text: the route comes from
/// <see cref="Route"/>, so a reply cannot produce an arbitrary URL or markup. A GUID the model invented or the user
/// cannot see ends on the entity page's own "not available" state.
/// </remarks>
public static class ChatEntityLinks
{
    private const string Open = "{{";
    private const string Close = "}}";
    private const int MaxNameLength = 80;

    // Longer than any valid token (kind, GUID and a clamped name), so a longer unfinished tail is plain text.
    private const int MaxTokenLength = 160;

    private static readonly Dictionary<string, EntityKind> Kinds = new(StringComparer.OrdinalIgnoreCase)
    {
        ["article"] = EntityKind.Article,
        ["item"] = EntityKind.Item,
        ["partition"] = EntityKind.Partition,
        ["user"] = EntityKind.User,
        ["user-group"] = EntityKind.UserGroup,
        ["service-account"] = EntityKind.ServiceAccount
    };

    public static string Route(EntityKind kind, Guid guid) => kind switch
    {
        EntityKind.Article => $"/articles/{guid}",
        EntityKind.Item => $"/items/{guid}",
        EntityKind.Partition => $"/partitions/{guid}",
        EntityKind.User => $"/users/{guid}",
        EntityKind.UserGroup => $"/user-groups/{guid}",
        EntityKind.ServiceAccount => $"/service-accounts/{guid}",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null)
    };

    public static bool CanOpen(UserAccess access, EntityKind kind) => kind switch
    {
        EntityKind.Article => access.CanReadArticles,
        EntityKind.Item => access.CanReadItems,
        EntityKind.Partition => access.CanReadPartitions,
        EntityKind.User => access.CanReadUsers,
        EntityKind.UserGroup => access.CanReadUserGroups,
        EntityKind.ServiceAccount => access.CanReadServiceAccounts,
        _ => false
    };

    /// <summary>
    /// Splits a reply into text and entity references.
    /// </summary>
    /// <param name="text">The reply so far.</param>
    /// <param name="streaming">
    /// When true the reply may still grow: a reference that is not finished yet is left out, so half a token never
    /// shows on screen. Pass false once the reply is complete.
    /// </param>
    public static IReadOnlyList<ChatSegment> Parse(string? text, bool streaming = false)
    {
        var segments = new List<ChatSegment>();

        if (string.IsNullOrEmpty(text))
        {
            return segments;
        }

        var position = 0;
        var plain = 0;

        while (position < text.Length)
        {
            var start = text.IndexOf(Open, position, StringComparison.Ordinal);

            if (start < 0)
            {
                break;
            }

            var end = text.IndexOf(Close, start + Open.Length, StringComparison.Ordinal);

            if (end < 0)
            {
                // No closing braces after this point. While streaming, a short tail may still become a token.
                if (streaming && text.Length - start <= MaxTokenLength)
                {
                    AddText(segments, text[plain..start]);

                    return segments;
                }

                break;
            }

            var inner = text.Substring(start + Open.Length, end - start - Open.Length);

            if (TryParseToken(inner, out var entity))
            {
                AddText(segments, text[plain..start]);
                segments.Add(entity);
                position = end + Close.Length;
                plain = position;
            }
            else
            {
                // Not a valid reference: keep it as text and look again from the second brace.
                position = start + 1;
            }
        }

        var tail = text[plain..];

        // A single trailing brace may be the first half of "{{" in a reply that is still arriving.
        if (streaming && tail.EndsWith('{'))
        {
            tail = tail[..^1];
        }

        AddText(segments, tail);

        return segments;
    }

    private static bool TryParseToken(string inner, out EntitySegment entity)
    {
        entity = null!;

        var colon = inner.IndexOf(':');
        var bar = inner.IndexOf('|');

        if (colon <= 0 || bar <= colon)
        {
            return false;
        }

        if (!Kinds.TryGetValue(inner[..colon].Trim(), out var kind))
        {
            return false;
        }

        if (!Guid.TryParse(inner[(colon + 1)..bar].Trim(), out var guid) || guid == Guid.Empty)
        {
            return false;
        }

        var name = Clean(inner[(bar + 1)..]);

        if (name.Length == 0 || name.Contains(Open, StringComparison.Ordinal))
        {
            return false;
        }

        entity = new EntitySegment(kind, guid, name);

        return true;
    }

    private static string Clean(string name)
    {
        var cleaned = name.Trim().ReplaceLineEndings(" ");

        return cleaned.Length <= MaxNameLength ? cleaned : cleaned[..MaxNameLength].TrimEnd() + "\u2026";
    }

    private static void AddText(List<ChatSegment> segments, string text)
    {
        if (text.Length > 0)
        {
            segments.Add(new TextSegment(text));
        }
    }
}
