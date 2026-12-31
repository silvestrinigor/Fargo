using Fargo.Web.Common;
using Fargo.Web.Items;
using Fargo.Web.Resources;
using System.ComponentModel.DataAnnotations;

namespace Fargo.Web.SupplyOrders;

/// <summary>
/// The input of the supply order create form. An order is created as a draft with its essentials; lines are added
/// afterwards while it is still a draft.
/// </summary>
public sealed class SupplyOrderCreateModel
{
    [Required(ErrorMessageResourceType = typeof(ValidationText), ErrorMessageResourceName = nameof(ValidationText.NameRequired))]
    [MaxLength(100, ErrorMessageResourceType = typeof(ValidationText), ErrorMessageResourceName = nameof(ValidationText.NameTooLong))]
    public string? Reference { get; set; }

    [MaxLength(500, ErrorMessageResourceType = typeof(ValidationText), ErrorMessageResourceName = nameof(ValidationText.DescriptionTooLong))]
    public string? Description { get; set; }

    public ContainerChoice? ReceivingContainer { get; set; }

    public List<NamedReference> Partitions { get; set; } = [];

    public bool HasInput =>
        !string.IsNullOrWhiteSpace(Reference)
        || !string.IsNullOrWhiteSpace(Description)
        || ReceivingContainer is not null
        || Partitions.Count > 0;
}
