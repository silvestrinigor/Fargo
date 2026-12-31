using Fargo.Web.Authentication;
using Fargo.Web.Components.Articles;
using Fargo.Web.Components.Items;
using Fargo.Web.Components.Partitions;
using Fargo.Web.Components.ServiceAccounts;
using Fargo.Web.Components.SupplyOrders;
using Fargo.Web.Components.Users;
using Fargo.Web.Items;
using Microsoft.FluentUI.AspNetCore.Components;
using RegularIcons = Microsoft.FluentUI.AspNetCore.Components.Icons.Regular;

namespace Fargo.Web.Common;

/// <summary>
/// One entity the create dialog offers.
/// </summary>
/// <param name="LabelKey">The resource key of the name in <c>LayoutText.resx</c>.</param>
/// <param name="DescriptionKey">The resource key of the one-line description in <c>LayoutText.resx</c>.</param>
/// <param name="Permission">The <c>ActionType</c> number the entity needs.</param>
/// <param name="Form">
/// The component that creates the entity inside the dialog. It takes a <see cref="CreateSession"/> parameter named
/// <c>Session</c> and reports through it.
/// </param>
public sealed record CreateOption(string LabelKey, string DescriptionKey, Func<Icon> Icon, int Permission, Type Form)
{
    /// <summary>
    /// Whether the user may use this option, when a single <see cref="Permission"/> does not decide it. When
    /// <see langword="null"/>, the option is offered if the user has <see cref="Permission"/>.
    /// </summary>
    public Func<UserAccess, bool>? Available { get; init; }
}

/// <summary>
/// The entities the create dialog offers. Adding an entity is adding an entry here and its form component.
/// </summary>
public static class CreateOptions
{
    public static readonly IReadOnlyList<CreateOption> All =
    [
        new(
            "Create_Option_Article",
            "Create_Option_Article_Description",
            () => new RegularIcons.Size24.Box(),
            FargoPermissions.CreateArticle,
            typeof(ArticleCreatePanel)),
        new(
            "Create_Option_Partition",
            "Create_Option_Partition_Description",
            () => new RegularIcons.Size24.Globe(),
            FargoPermissions.CreatePartition,
            typeof(PartitionCreatePanel)),
        new(
            "Create_Option_User",
            "Create_Option_User_Description",
            () => new RegularIcons.Size24.Person(),
            FargoPermissions.CreateUser,
            typeof(UserCreatePanel)),
        new(
            "Create_Option_UserGroup",
            "Create_Option_UserGroup_Description",
            () => new RegularIcons.Size24.People(),
            FargoPermissions.CreateUserGroup,
            typeof(UserGroupCreatePanel)),
        new(
            "Create_Option_Item",
            "Create_Option_Item_Description",
            () => new RegularIcons.Size24.BoxMultiple(),
            FargoPermissions.CreateItem,
            typeof(ItemCreatePanel)),
        new(
            "Create_Option_Kit",
            "Create_Option_Kit_Description",
            () => new RegularIcons.Size24.BoxToolbox(),
            FargoPermissions.AssembleArticle,
            typeof(KitAssemblePanel)),
        new(
            "Create_Option_StockEvent",
            "Create_Option_StockEvent_Description",
            () => new RegularIcons.Size24.ArrowSwap(),
            FargoPermissions.CreateItem,
            typeof(StockEventCreatePanel))
        {
            // Adding, removing or moving stock needs CreateItem; marking lost or found needs MarkItemLost.
            Available = StockEventPolicy.CanRecordAny
        },
        new(
            "Create_Option_ServiceAccount",
            "Create_Option_ServiceAccount_Description",
            () => new RegularIcons.Size24.Bot(),
            FargoPermissions.CreateServiceAccount,
            typeof(ServiceAccountCreatePanel)),
        new(
            "Create_Option_SupplyOrder",
            "Create_Option_SupplyOrder_Description",
            () => new RegularIcons.Size24.ClipboardTextLtr(),
            FargoPermissions.CreateSupplyOrder,
            typeof(SupplyOrderCreatePanel))
    ];

    public static CreateOption Partition => All.Single(option => option.Form == typeof(PartitionCreatePanel));

    public static CreateOption UserGroup => All.Single(option => option.Form == typeof(UserGroupCreatePanel));

    /// <summary>
    /// The entities the user has the permission for. The API enforces the permissions anyway.
    /// </summary>
    public static IReadOnlyList<CreateOption> For(UserAccess access)
        => All.Where(option => option.Available?.Invoke(access) ?? access.Has(option.Permission)).ToList();
}

/// <summary>
/// The state shared between the create dialog and the form inside it.
/// </summary>
public sealed class CreateSession
{
    /// <summary>The form has input that closing the dialog would lose.</summary>
    public bool HasInput { get; set; }

    /// <summary>Called by the form after a create, with the page to open; the dialog closes and opens it.</summary>
    public Func<string, Task> Created { get; set; } = _ => Task.CompletedTask;

    /// <summary>Called by the form to close the dialog without creating anything.</summary>
    public Func<Task> Cancel { get; set; } = () => Task.CompletedTask;
}

/// <summary>
/// Tells open pages that an entity was created, so a list can show it without a reload.
/// </summary>
/// <remarks>
/// Scoped: it reaches the pages of one circuit only. Other users see the entity the next time they load the list.
/// </remarks>
public sealed class CreatedEntities
{
    public event Func<string, Guid, Task>? Created;

    public async Task NotifyAsync(string kind, Guid guid)
    {
        if (Created is { } handlers)
        {
            foreach (var handler in handlers.GetInvocationList().Cast<Func<string, Guid, Task>>())
            {
                await handler(kind, guid);
            }
        }
    }
}
