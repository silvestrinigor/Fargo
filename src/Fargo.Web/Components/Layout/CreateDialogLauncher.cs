using Fargo.Web.Common;
using Fargo.Web.Resources;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using Microsoft.FluentUI.AspNetCore.Components;

namespace Fargo.Web.Components.Layout;

/// <summary>
/// Opens the create dialog and, after a create, the page of the new entity.
/// </summary>
/// <remarks>
/// The New button opens it on the choice of entity. A page can open it on one entity's form with values filled in,
/// such as "New child partition", which passes the parent.
/// </remarks>
public sealed class CreateDialogLauncher(
    IDialogService dialogs, NavigationManager navigation, IStringLocalizer<LayoutText> text)
{
    public async Task OpenAsync(
        IReadOnlyList<CreateOption> options,
        CreateOption? start = null,
        IReadOnlyDictionary<string, object>? formParameters = null)
    {
        IDialogReference? dialog = null;
        string? openAfter = null;

        var session = new CreateSession();

        session.Created = async route =>
        {
            openAfter = route;
            session.HasInput = false;

            if (dialog is not null)
            {
                await dialog.CloseAsync();
            }
        };

        session.Cancel = async () =>
        {
            if (dialog is not null)
            {
                await dialog.CloseAsync();
            }
        };

        var parameters = new DialogParameters
        {
            Title = text["Create_DialogTitle"],
            Width = "min(760px, 95vw)",
            // Kept in step with the scroll bound of the create forms (ArticleCreateForm.razor.css).
            Height = "min(720px, 90vh)",
            PrimaryAction = null,
            SecondaryAction = null,
            PreventDismissOnOverlayClick = true,
            TrapFocus = true,
            // The body is a grid row of the dialog: min-height 0 keeps it inside the dialog, and the content scrolls
            // inside its own areas instead of the whole body.
            DialogBodyStyle = "min-height: 0; overflow: hidden; display: flex; flex-direction: column;",
            // Closing with the X or Esc asks first when the form has input.
            ValidateDialogAsync = async () => !session.HasInput || await ConfirmDiscardAsync()
        };

        dialog = await dialogs.ShowDialogAsync<CreateEntityDialog>(
            new CreateEntityDialogData(options, session, ConfirmDiscardAsync, start, formParameters), parameters);

        await dialog.Result;

        if (openAfter is not null)
        {
            navigation.NavigateTo(openAfter);
        }
    }

    private async Task<bool> ConfirmDiscardAsync()
    {
        var confirm = await dialogs.ShowConfirmationAsync(
            text["Create_DiscardMessage"],
            text["Create_DiscardConfirm"],
            text["Create_DiscardKeep"],
            text["Create_DiscardTitle"]);

        return !(await confirm.Result).Cancelled;
    }
}
