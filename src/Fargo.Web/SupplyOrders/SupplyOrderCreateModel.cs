using Fargo.Web.Common;
using Fargo.Web.Items;
using Fargo.Web.Resources;
using System.ComponentModel.DataAnnotations;

namespace Fargo.Web.SupplyOrders;

/// <summary>One article and quantity to order, as the create form collects it before the order exists.</summary>
public sealed record SupplyOrderDraftLine(Guid ArticleGuid, string ArticleName, double Quantity);

/// <summary>
/// The input of the supply order create form. An order is created as a draft with its essentials and, optionally, its
/// first lines; more lines can be added afterwards while it is still a draft.
/// </summary>
public sealed class SupplyOrderCreateModel
{
    [Required(ErrorMessageResourceType = typeof(ValidationText), ErrorMessageResourceName = nameof(ValidationText.NameRequired))]
    [MaxLength(100, ErrorMessageResourceType = typeof(ValidationText), ErrorMessageResourceName = nameof(ValidationText.NameTooLong))]
    public string? Reference { get; set; }

    [MaxLength(500, ErrorMessageResourceType = typeof(ValidationText), ErrorMessageResourceName = nameof(ValidationText.DescriptionTooLong))]
    public string? Description { get; set; }

    public ContainerChoice? ReceivingContainer { get; set; }

    public List<SupplyOrderDraftLine> Lines { get; set; } = [];

    public List<NamedReference> Partitions { get; set; } = [];

    public bool HasInput =>
        !string.IsNullOrWhiteSpace(Reference)
        || !string.IsNullOrWhiteSpace(Description)
        || ReceivingContainer is not null
        || Lines.Count > 0
        || Partitions.Count > 0;
}

