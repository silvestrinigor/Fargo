using Fargo.Web.Authentication;

namespace Fargo.Web.Chat;

/// <summary>The signed-in user's identifier, as the chat uses it to key saved conversations.</summary>
public interface IChatUser
{
    Task<Guid> GetIdAsync(CancellationToken cancellationToken = default);
}

internal sealed class ChatUser(CurrentUserApi api) : IChatUser
{
    public Task<Guid> GetIdAsync(CancellationToken cancellationToken = default) => api.GetUserIdAsync(cancellationToken);
}
