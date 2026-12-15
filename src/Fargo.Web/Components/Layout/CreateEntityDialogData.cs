using Fargo.Web.Common;

namespace Fargo.Web.Components.Layout;

/// <summary>
/// What the create dialog shows and how it reaches back to its opener.
/// </summary>
/// <param name="Start">The entity whose form opens right away, skipping the choice, or <see langword="null"/>.</param>
/// <param name="FormParameters">
/// Extra parameters for the form of <paramref name="Start"/>, such as the parent of a new child partition.
/// </param>
public sealed record CreateEntityDialogData(
    IReadOnlyList<CreateOption> Options,
    CreateSession Session,
    Func<Task<bool>> ConfirmDiscard,
    CreateOption? Start = null,
    IReadOnlyDictionary<string, object>? FormParameters = null);
