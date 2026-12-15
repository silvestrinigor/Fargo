using Fargo.Web.Common;

namespace Fargo.Web.Components.Layout;

/// <summary>
/// What the create dialog shows and how it reaches back to its opener.
/// </summary>
public sealed record CreateEntityDialogData(
    IReadOnlyList<CreateOption> Options,
    CreateSession Session,
    Func<Task<bool>> ConfirmDiscard);