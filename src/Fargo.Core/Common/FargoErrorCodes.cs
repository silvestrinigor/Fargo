namespace Fargo.Core.Common;

/// <summary>
/// A stable, machine-readable error code and what it means.
/// </summary>
/// <param name="Parameters">The names of the values the error reports in <c>parameters</c>.</param>
public sealed record FargoErrorCodeInfo(string Code, string Description, IReadOnlyList<string> Parameters);

/// <summary>
/// The error codes the API reports in the <c>errorCode</c> extension of a problem response, so a client can word
/// the error itself (for example in the user's language) instead of showing the English <c>detail</c>.
/// </summary>
/// <remarks>
/// <para>
/// Codes are a public contract: named <c>Area.Problem</c>, never renamed and never reused. A new code is not a
/// breaking change, so clients fall back to the <c>errorType</c> and the status for a code they do not know.
/// </para>
/// <para>
/// Every code is listed in <see cref="All"/> and documented in <c>docs/web-api/error-codes.md</c>; a test keeps the
/// three in step.
/// </para>
/// </remarks>
public static class FargoErrorCodes
{
    // Generic codes: an error whose throw site has no specific code yet reports the one of its error type.
    public const string GenericError = "Generic.Error";
    public const string GenericInvalidOperation = "Generic.InvalidOperation";
    public const string GenericEntityNotFound = "Generic.EntityNotFound";
    public const string GenericPermissionDenied = "Generic.PermissionDenied";
    public const string GenericAccessDenied = "Generic.AccessDenied";
    public const string GenericInvalidCredentials = "Generic.InvalidCredentials";
    public const string GenericNotAuthorized = "Generic.NotAuthorized";
    public const string GenericConflict = "Generic.Conflict";

    // Requests and values.
    public const string RequestInvalid = "Request.Invalid";
    public const string RequestSortFieldInvalid = "Request.SortFieldInvalid";
    public const string RequestEventTypeNeedsSingleKind = "Request.EventTypeNeedsSingleKind";
    public const string ValueInvalid = "Value.Invalid";
    public const string ValueNotString = "Value.NotString";
    public const string ValueNotInteger = "Value.NotInteger";
    public const string ValueMeasureInvalid = "Value.MeasureInvalid";
    public const string ValueMeasureUnitInvalid = "Value.MeasureUnitInvalid";
    public const string ValueColorInvalid = "Value.ColorInvalid";
    public const string ValueScalarInvalid = "Value.ScalarInvalid";

    // Actors, access and identity.
    public const string ActorNotFound = "Actor.NotFound";
    public const string ActorPermissionDenied = "Actor.PermissionDenied";
    public const string ActorAccessDenied = "Actor.AccessDenied";
    public const string ActorNoPartitionAccess = "Actor.NoPartitionAccess";
    public const string ActorGlobalPartitionRequired = "Actor.GlobalPartitionRequired";
    public const string ActorCannotChangeOwnPermissions = "Actor.CannotChangeOwnPermissions";
    public const string ActorPermissionChangeEmpty = "Actor.PermissionChangeEmpty";
    public const string ActorPermissionChangeConflicting = "Actor.PermissionChangeConflicting";
    public const string ActorChangeConflicting = "Actor.ChangeConflicting";
    public const string ActorUserGroupChangeEmpty = "Actor.UserGroupChangeEmpty";
    public const string ActorPartitionChangeEmpty = "Actor.PartitionChangeEmpty";
    public const string ActorSystemCannotBeModified = "Actor.SystemCannotBeModified";
    public const string ActorNotSystem = "Actor.NotSystem";
    public const string EntityNotFound = "Entity.NotFound";
    public const string EntityPartitionLimitExceeded = "Entity.PartitionLimitExceeded";
    public const string IdentityInvalidCredentials = "Identity.InvalidCredentials";
    public const string IdentityPasswordChangeRequired = "Identity.PasswordChangeRequired";
    public const string IdentityTooManyAttempts = "Identity.TooManyAttempts";
    public const string IdempotencyKeyReused = "Idempotency.KeyReused";
    public const string IdempotencyKeyEmpty = "Idempotency.KeyEmpty";
    public const string Concurrency = "Concurrency.Conflict";
    public const string UniqueConstraint = "Data.AlreadyExists";
    public const string ServiceUnavailable = "Service.Unavailable";
    public const string ServiceAccountClientIdInUse = "ServiceAccount.ClientIdInUse";

    // Articles.
    public const string ArticleKitWithoutComponents = "Article.KitWithoutComponents";
    public const string ArticleKitComponentsTrackedDifferently = "Article.KitComponentsTrackedDifferently";
    public const string ArticleTrackingModeInvalid = "Article.TrackingModeInvalid";
    public const string ArticleInactive = "Article.Inactive";
    public const string ArticleGlobalPartitionRequired = "Article.GlobalPartitionRequired";
    public const string ArticleContainerMaxMassNotPositive = "Article.ContainerMaxMassNotPositive";
    public const string ArticleContainerMaxVolumeNotPositive = "Article.ContainerMaxVolumeNotPositive";
    public const string ArticleContainerAllowedArticleRepeated = "Article.ContainerAllowedArticleRepeated";
    public const string ArticleContainerAllowsItself = "Article.ContainerAllowsItself";
    public const string ArticleContainerMaxQuantityNotEntityTracked = "Article.ContainerMaxQuantityNotEntityTracked";
    public const string ArticleKitContainsItself = "Article.KitContainsItself";
    public const string ArticlePackReferencesItself = "Article.PackReferencesItself";
    public const string ArticlePackTrackingModeNotAllowed = "Article.PackTrackingModeNotAllowed";
    public const string ArticleVariationOfContainerNotAllowed = "Article.VariationOfContainerNotAllowed";
    public const string ArticleKitComponentRepeated = "Article.KitComponentRepeated";
    public const string ArticleComponentQuantityNotWhole = "Article.ComponentQuantityNotWhole";
    public const string ArticleHasItems = "Article.HasItems";
    public const string ArticleIsDependency = "Article.IsDependency";
    public const string ArticleExternalIdInUse = "Article.ExternalIdInUse";

    // Partitions.
    public const string PartitionGlobalHasNoParent = "Partition.GlobalHasNoParent";
    public const string PartitionOwnParent = "Partition.OwnParent";
    public const string PartitionGlobalCannotBeDeleted = "Partition.GlobalCannotBeDeleted";
    public const string PartitionCircularHierarchy = "Partition.CircularHierarchy";
    public const string PartitionHasChildren = "Partition.HasChildren";
    public const string PartitionParentRequired = "Partition.ParentRequired";
    public const string PartitionLimitReached = "Partition.LimitReached";

    // Users and user groups.
    public const string UserNameidInUse = "User.NameidInUse";
    public const string UserAdminCannotBeDeactivated = "User.AdminCannotBeDeactivated";
    public const string UserAdminPermissionCannotBeRevoked = "User.AdminPermissionCannotBeRevoked";
    public const string UserAdminPartitionMustBeGlobal = "User.AdminPartitionMustBeGlobal";
    public const string UserAdminGlobalAccessCannotBeRevoked = "User.AdminGlobalAccessCannotBeRevoked";
    public const string UserAdminCannotBeDeleted = "User.AdminCannotBeDeleted";
    public const string UserAdminMustStayInAdministrators = "User.AdminMustStayInAdministrators";
    public const string UserCannotDeleteSelf = "User.CannotDeleteSelf";
    public const string UserCannotResetOwnPassword = "User.CannotResetOwnPassword";
    public const string UserPasswordExpirationNegative = "User.PasswordExpirationNegative";
    public const string UserGroupNameidInUse = "UserGroup.NameidInUse";
    public const string UserGroupAdministratorsGlobalAccessCannotBeRevoked = "UserGroup.AdministratorsGlobalAccessCannotBeRevoked";
    public const string UserGroupAdministratorsPartitionMustBeGlobal = "UserGroup.AdministratorsPartitionMustBeGlobal";
    public const string UserGroupAdministratorsPermissionCannotBeRevoked = "UserGroup.AdministratorsPermissionCannotBeRevoked";
    public const string UserGroupAdministratorsCannotBeDeactivated = "UserGroup.AdministratorsCannotBeDeactivated";
    public const string UserGroupAdministratorsCannotBeDeleted = "UserGroup.AdministratorsCannotBeDeleted";
    public const string UserGroupAdministratorsCannotHaveParent = "UserGroup.AdministratorsCannotHaveParent";
    public const string UserGroupOwnParent = "UserGroup.OwnParent";
    public const string UserGroupHasChildren = "UserGroup.HasChildren";
    public const string UserGroupCircularHierarchy = "UserGroup.CircularHierarchy";

    // Items.
    public const string ItemNotEntityTracked = "Item.NotEntityTracked";
    public const string ItemOwnParent = "Item.OwnParent";
    public const string ItemNotAContainer = "Item.NotAContainer";
    public const string ItemNotInContainer = "Item.NotInContainer";
    public const string ItemFixedCannotMove = "Item.FixedCannotMove";
    public const string ItemConsumedIntoItself = "Item.ConsumedIntoItself";
    public const string ItemNotActive = "Item.NotActive";
    public const string ItemFixedCannotBeConsumed = "Item.FixedCannotBeConsumed";
    public const string ItemNotConsumed = "Item.NotConsumed";
    public const string ItemConsumedCannotBeChanged = "Item.ConsumedCannotBeChanged";
    public const string ItemGlobalPartitionRequired = "Item.GlobalPartitionRequired";
    public const string ItemCircularContainment = "Item.CircularContainment";
    public const string ItemArticleNotAllowedInContainer = "Item.ArticleNotAllowedInContainer";
    public const string ItemContainerMaxQuantityExceeded = "Item.ContainerMaxQuantityExceeded";
    public const string ItemContainerMaxMassExceeded = "Item.ContainerMaxMassExceeded";
    public const string ItemContainerMaxVolumeExceeded = "Item.ContainerMaxVolumeExceeded";
    public const string ItemProducedAtInFuture = "Item.ProducedAtInFuture";
    public const string ItemProducedAtAmbiguous = "Item.ProducedAtAmbiguous";
    public const string ItemNameTooLong = "Item.NameTooLong";

    // Assembling kits and packs.
    public const string AssemblyNotKitOrPack = "Assembly.NotKitOrPack";
    public const string AssemblyComponentQuantityNotWhole = "Assembly.ComponentQuantityNotWhole";
    public const string AssemblyUnitsNotWhole = "Assembly.UnitsNotWhole";
    public const string AssemblyKitEventTracked = "Assembly.KitEventTracked";
    public const string AssemblyNoComponentItems = "Assembly.NoComponentItems";
    public const string AssemblyComponentItemRepeated = "Assembly.ComponentItemRepeated";
    public const string AssemblyItemNotAComponent = "Assembly.ItemNotAComponent";
    public const string AssemblyDifferentContainers = "Assembly.DifferentContainers";
    public const string AssemblyContainerNotEmpty = "Assembly.ContainerNotEmpty";
    public const string AssemblyComponentCountMismatch = "Assembly.ComponentCountMismatch";
    public const string AssemblyStockContainerRequired = "Assembly.StockContainerRequired";
    public const string AssemblyRestoreItemMismatch = "Assembly.RestoreItemMismatch";

    // Stock.
    public const string StockQuantityNotPositive = "Stock.QuantityNotPositive";
    public const string StockHorizonCannotMoveBack = "Stock.HorizonCannotMoveBack";
    public const string StockCompactedEventCountNegative = "Stock.CompactedEventCountNegative";
    public const string StockArticleNotEventTracked = "Stock.ArticleNotEventTracked";
    public const string StockSameContainer = "Stock.SameContainer";
    public const string StockOpeningBalanceInvalid = "Stock.OpeningBalanceInvalid";
    public const string StockInsufficient = "Stock.Insufficient";
    public const string StockBeforeHorizon = "Stock.BeforeHorizon";
    public const string StockMoveContainersRequired = "Stock.MoveContainersRequired";
    public const string StockContainerRequired = "Stock.ContainerRequired";

    // Supply orders.
    public const string SupplyOrderArticleAlreadyOnOrder = "SupplyOrder.ArticleAlreadyOnOrder";
    public const string SupplyOrderNotDraft = "SupplyOrder.NotDraft";
    public const string SupplyOrderNoLines = "SupplyOrder.NoLines";
    public const string SupplyOrderNoReceivingContainer = "SupplyOrder.NoReceivingContainer";
    public const string SupplyOrderNotReceivable = "SupplyOrder.NotReceivable";
    public const string SupplyOrderNotCancellable = "SupplyOrder.NotCancellable";
    public const string SupplyOrderNotClosable = "SupplyOrder.NotClosable";
    public const string SupplyOrderGlobalPartitionRequired = "SupplyOrder.GlobalPartitionRequired";
    public const string SupplyOrderArticleNotOnOrder = "SupplyOrder.ArticleNotOnOrder";
    public const string SupplyOrderNotEditable = "SupplyOrder.NotEditable";
    public const string SupplyOrderReceivedQuantityNotPositive = "SupplyOrder.ReceivedQuantityNotPositive";
    public const string SupplyOrderLineQuantityNotPositive = "SupplyOrder.LineQuantityNotPositive";
    public const string SupplyOrderOrderedQuantityNotWhole = "SupplyOrder.OrderedQuantityNotWhole";
    public const string SupplyOrderReceiveNoLines = "SupplyOrder.ReceiveNoLines";
    public const string SupplyOrderReceivedQuantityNotWhole = "SupplyOrder.ReceivedQuantityNotWhole";

    // Settings.
    public const string SettingRetentionOutOfRange = "Setting.RetentionOutOfRange";
    public const string SettingKeyUnknown = "Setting.KeyUnknown";
    public const string SettingScopeUnknown = "Setting.ScopeUnknown";
    public const string SettingScopeNotAllowed = "Setting.ScopeNotAllowed";
    public const string SettingDataLossNotAcknowledged = "Setting.DataLossNotAcknowledged";
    public const string SettingEventTypeUnknown = "Setting.EventTypeUnknown";

    // Measurement units.
    public const string MeasureMassUnitNotSupported = "Measure.MassUnitNotSupported";
    public const string MeasureLengthUnitNotSupported = "Measure.LengthUnitNotSupported";
    public const string MeasureVolumeUnitNotSupported = "Measure.VolumeUnitNotSupported";

    /// <summary>The error type's generic code, for an error with no specific code.</summary>
    public static string ForErrorType(FargoErrorType? errorType) => errorType switch
    {
        FargoErrorType.InvalidOperation => GenericInvalidOperation,
        FargoErrorType.EntityNotFound => GenericEntityNotFound,
        FargoErrorType.PermissionDenied => GenericPermissionDenied,
        FargoErrorType.AccessDenied => GenericAccessDenied,
        FargoErrorType.InvalidCredentials => GenericInvalidCredentials,
        FargoErrorType.NotAuthorized => GenericNotAuthorized,
        FargoErrorType.Conflict => GenericConflict,
        _ => GenericError
    };

    public static readonly IReadOnlyList<FargoErrorCodeInfo> All =
    [
        new(GenericError, "An error with no more specific code.", []),
        new(GenericInvalidOperation, "The operation is not allowed in the current state; no more specific code yet.", []),
        new(GenericEntityNotFound, "An entity was not found; no more specific code yet.", []),
        new(GenericPermissionDenied, "The caller lacks a permission; no more specific code yet.", []),
        new(GenericAccessDenied, "The caller has no access to an entity; no more specific code yet.", []),
        new(GenericInvalidCredentials, "The credentials were rejected; no more specific code yet.", []),
        new(GenericNotAuthorized, "The caller is not authorized; no more specific code yet.", []),
        new(GenericConflict, "The request conflicts with the current data; no more specific code yet.", []),

        new(RequestInvalid, "The request could not be read, for example malformed JSON.", []),
        new(RequestSortFieldInvalid, "A list cannot be sorted by the requested field.", ["field", "allowedFields"]),
        new(RequestEventTypeNeedsSingleKind, "The event type filter can only be used with exactly one event kind.", []),
        new(ValueInvalid, "A value is not valid for its field.", ["type"]),
        new(ValueNotString, "A value must be text.", ["type"]),
        new(ValueNotInteger, "A value must be a whole number.", ["type"]),
        new(ValueMeasureInvalid, "A measure must be a number and a unit, such as \"2.5 kg\".", ["type", "units"]),
        new(ValueMeasureUnitInvalid, "The unit of a measure is not one of the accepted units.", ["type", "unit", "units"]),
        new(ValueColorInvalid, "A color must be # and six hexadecimal digits.", []),
        new(ValueScalarInvalid, "A quantity must be a number.", []),

        new(ActorNotFound, "The caller's actor does not exist or is inactive.", ["actorType"]),
        new(ActorPermissionDenied, "The caller lacks the permission the operation needs.", ["actionType"]),
        new(ActorAccessDenied, "The caller has no access to the partitions of an entity.", ["entityType"]),
        new(ActorNoPartitionAccess, "The caller has no partition to put a new entity in.", []),
        new(ActorGlobalPartitionRequired, "The global partition cannot be removed from an actor.", []),
        new(ActorCannotChangeOwnPermissions, "An actor cannot change its own permissions.", []),
        new(ActorPermissionChangeEmpty, "A permission change must add or remove at least one permission.", []),
        new(ActorPermissionChangeConflicting, "A permission cannot be added and removed in the same request.", ["permissions"]),
        new(ActorChangeConflicting, "A user group or partition cannot be added and removed in the same request.", []),
        new(ActorUserGroupChangeEmpty, "A user group change must add or remove at least one user group.", []),
        new(ActorPartitionChangeEmpty, "A partition change must add or remove at least one partition.", []),
        new(ActorSystemCannotBeModified, "The built-in System actor cannot be modified or deleted.", []),
        new(ActorNotSystem, "The operation can only be performed by the built-in System actor.", []),
        new(EntityNotFound, "An entity does not exist or the caller cannot see it.", ["entityType"]),
        new(EntityPartitionLimitExceeded, "An entity cannot belong to more than the allowed number of partitions.", ["max"]),
        new(IdentityInvalidCredentials, "The user name or password is wrong.", []),
        new(IdentityPasswordChangeRequired, "The user must change the password before signing in.", []),
        new(IdentityTooManyAttempts, "Too many sign-in attempts; wait before trying again.", ["retryAfterSeconds"]),
        new(IdempotencyKeyReused, "The idempotency key was already used for a different request.", []),
        new(IdempotencyKeyEmpty, "The idempotency key cannot be the empty GUID.", []),
        new(Concurrency, "The data was changed by someone else; read it again and retry.", []),
        new(UniqueConstraint, "A value that must be unique is already used.", []),
        new(ServiceUnavailable, "A service the API depends on is not available.", []),
        new(ServiceAccountClientIdInUse, "The client id is already used by another service account.", ["clientId"]),

        new(ArticleKitWithoutComponents, "A kit needs at least one component.", []),
        new(ArticleKitComponentsTrackedDifferently, "All components of a kit must have the same tracking mode.", []),
        new(ArticleTrackingModeInvalid, "The tracking mode is not one of the known values.", ["trackingMode"]),
        new(ArticleInactive, "An inactive article cannot be used for this.", []),
        new(ArticleGlobalPartitionRequired, "The global partition cannot be removed from an article.", []),
        new(ArticleContainerMaxMassNotPositive, "The maximum mass of a container must be greater than zero.", []),
        new(ArticleContainerMaxVolumeNotPositive, "The maximum volume of a container must be greater than zero.", []),
        new(ArticleContainerAllowedArticleRepeated, "An article is already among the container's allowed articles.", []),
        new(ArticleContainerAllowsItself, "A container cannot allow itself as one of its contents.", []),
        new(ArticleContainerMaxQuantityNotEntityTracked, "A maximum quantity is only allowed for an entity-tracked allowed article.", []),
        new(ArticleKitContainsItself, "A kit cannot contain itself.", []),
        new(ArticlePackReferencesItself, "A pack cannot be made of itself.", []),
        new(ArticlePackTrackingModeNotAllowed, "A pack can only be tracked differently from its source to make an entity-tracked pack of an event-tracked source.", []),
        new(ArticleVariationOfContainerNotAllowed, "A container article cannot have variations; create another container article instead.", []),
        new(ArticleKitComponentRepeated, "An article appears more than once among the kit's components.", []),
        new(ArticleComponentQuantityNotWhole, "An entity-tracked article in a pack or kit needs a whole-number quantity.", []),
        new(ArticleHasItems, "The article has items, so it cannot be deleted.", []),
        new(ArticleIsDependency, "Another article is built from this one, so it cannot be deleted.", []),
        new(ArticleExternalIdInUse, "The external id is already used by another article.", ["externalId"]),

        new(PartitionGlobalHasNoParent, "The global partition cannot have a parent.", []),
        new(PartitionOwnParent, "A partition cannot be its own parent.", []),
        new(PartitionGlobalCannotBeDeleted, "The global partition cannot be deleted.", []),
        new(PartitionCircularHierarchy, "The new parent is below the partition, which would make a loop.", []),
        new(PartitionHasChildren, "The partition has child partitions, so it cannot be deleted.", []),
        new(PartitionParentRequired, "No parent partition was given and the caller cannot access the default global partition.", []),
        new(PartitionLimitReached, "The maximum number of partitions has been reached.", ["max"]),

        new(UserNameidInUse, "The Nameid is already used by another user.", ["nameid"]),
        new(UserAdminCannotBeDeactivated, "The admin user cannot be deactivated.", []),
        new(UserAdminPermissionCannotBeRevoked, "A permission cannot be revoked from the admin user.", ["actionType"]),
        new(UserAdminPartitionMustBeGlobal, "The admin user can only be associated with the global partition.", []),
        new(UserAdminGlobalAccessCannotBeRevoked, "The admin user cannot lose access to the global partition.", []),
        new(UserAdminCannotBeDeleted, "The admin user cannot be deleted.", []),
        new(UserAdminMustStayInAdministrators, "The admin user cannot be removed from the administrators user group.", []),
        new(UserCannotDeleteSelf, "A user cannot delete itself.", []),
        new(UserCannotResetOwnPassword, "An actor cannot reset its own password; it changes it through the identity endpoint.", []),
        new(UserPasswordExpirationNegative, "The password expiration period cannot be negative.", []),
        new(UserGroupNameidInUse, "The Nameid is already used by another user group.", ["nameid"]),
        new(UserGroupAdministratorsGlobalAccessCannotBeRevoked, "The administrators user group cannot lose access to the global partition.", []),
        new(UserGroupAdministratorsPartitionMustBeGlobal, "The administrators user group can only be associated with the global partition.", []),
        new(UserGroupAdministratorsPermissionCannotBeRevoked, "A permission cannot be revoked from the administrators user group.", ["actionType"]),
        new(UserGroupAdministratorsCannotBeDeactivated, "The administrators user group cannot be deactivated.", []),
        new(UserGroupAdministratorsCannotBeDeleted, "The administrators user group cannot be deleted.", []),
        new(UserGroupAdministratorsCannotHaveParent, "The administrators user group cannot be placed inside another user group.", []),
        new(UserGroupOwnParent, "A user group cannot be its own parent.", []),
        new(UserGroupHasChildren, "The user group has child user groups, so it cannot be deleted.", []),
        new(UserGroupCircularHierarchy, "The new parent is below the user group, which would make a loop.", []),

        new(ItemNotEntityTracked, "An item can only be created for an entity-tracked article.", []),
        new(ItemOwnParent, "An item cannot be its own parent container.", []),
        new(ItemNotAContainer, "The item is not a container item.", []),
        new(ItemNotInContainer, "The item is not inside a container.", []),
        new(ItemFixedCannotMove, "A fixed item cannot be moved into or out of a container.", []),
        new(ItemConsumedIntoItself, "An item cannot be consumed into itself.", []),
        new(ItemNotActive, "The operation needs an active item.", ["status"]),
        new(ItemFixedCannotBeConsumed, "A fixed item cannot be consumed.", []),
        new(ItemNotConsumed, "Only a consumed item can be restored.", ["status"]),
        new(ItemConsumedCannotBeChanged, "A consumed item cannot be changed until it is restored by disassembly.", []),
        new(ItemGlobalPartitionRequired, "The global partition cannot be removed from an item.", []),
        new(ItemCircularContainment, "The new parent container is inside the item, which would make a loop.", []),
        new(ItemArticleNotAllowedInContainer, "The container does not allow the article of the item.", []),
        new(ItemContainerMaxQuantityExceeded, "The container would hold more of the article than its maximum quantity.", ["maxQuantity"]),
        new(ItemContainerMaxMassExceeded, "The container would hold more than its maximum mass.", ["maxMass", "unit", "unknownCount"]),
        new(ItemContainerMaxVolumeExceeded, "The container would hold more than its maximum volume.", ["maxVolume", "unit", "unknownCount"]),
        new(ItemProducedAtInFuture, "The production date is in the future.", ["producedAt"]),
        new(ItemProducedAtAmbiguous, "Give either the production date or producedNow, not both.", []),
        new(ItemNameTooLong, "The item name is longer than the maximum length.", []),

        new(AssemblyNotKitOrPack, "Only a kit or a pack can be assembled or disassembled.", ["articleType"]),
        new(AssemblyComponentQuantityNotWhole, "A component needs a fractional quantity, so entity-tracked stock cannot be assembled.", []),
        new(AssemblyUnitsNotWhole, "An entity-tracked kit or pack is assembled in whole units.", []),
        new(AssemblyKitEventTracked, "An event-tracked kit is assembled through a stock event, not through items.", []),
        new(AssemblyNoComponentItems, "At least one component item is required.", []),
        new(AssemblyComponentItemRepeated, "A component item is listed more than once.", []),
        new(AssemblyItemNotAComponent, "An item given is not an item of a component of the kit.", []),
        new(AssemblyDifferentContainers, "All component items must be directly inside the same container.", []),
        new(AssemblyContainerNotEmpty, "A container item that still has contents cannot be consumed.", []),
        new(AssemblyComponentCountMismatch, "The number of items given for a component is not the number the kit needs.", ["needed", "given"]),
        new(AssemblyStockContainerRequired, "Converting event stock into a pack item needs the container the stock is in.", []),
        new(AssemblyRestoreItemMismatch, "The item to restore is not a consumed pack item of this article.", []),

        new(StockQuantityNotPositive, "The quantity must be greater than zero.", []),
        new(StockHorizonCannotMoveBack, "The stock history horizon of an article cannot move back.", []),
        new(StockCompactedEventCountNegative, "The number of compacted events cannot be negative.", []),
        new(StockArticleNotEventTracked, "Stock events only exist for an event-tracked article.", []),
        new(StockSameContainer, "A stock move needs different origin and destination containers.", []),
        new(StockOpeningBalanceInvalid, "An opening balance needs a non-zero, finite net quantity.", []),
        new(StockInsufficient, "The container holds less of the article than needed.", ["available", "needed"]),
        new(StockBeforeHorizon, "The event is dated before the stock history horizon of the article.", ["horizon"]),
        new(StockMoveContainersRequired, "A stock move needs an origin and a destination container.", []),
        new(StockContainerRequired, "Event-tracked stock must be inside a container.", []),

        new(SupplyOrderArticleAlreadyOnOrder, "The article is already on the supply order.", []),
        new(SupplyOrderNotDraft, "Only a draft order can be placed.", ["status"]),
        new(SupplyOrderNoLines, "A supply order needs at least one line before it can be placed.", []),
        new(SupplyOrderNoReceivingContainer, "A supply order needs a receiving container before it can be placed or received.", []),
        new(SupplyOrderNotReceivable, "Stock cannot be received against an order in this status.", ["status"]),
        new(SupplyOrderNotCancellable, "An order in this status cannot be cancelled.", ["status"]),
        new(SupplyOrderNotClosable, "An order in this status cannot be closed.", ["status"]),
        new(SupplyOrderGlobalPartitionRequired, "The global partition cannot be removed from a supply order.", []),
        new(SupplyOrderArticleNotOnOrder, "The article is not on the supply order.", []),
        new(SupplyOrderNotEditable, "An order in this status cannot be modified.", ["status"]),
        new(SupplyOrderReceivedQuantityNotPositive, "The received quantity must be greater than zero.", []),
        new(SupplyOrderLineQuantityNotPositive, "The quantity of a supply order line must be greater than zero.", []),
        new(SupplyOrderOrderedQuantityNotWhole, "The ordered quantity of an entity-tracked article must be a whole number.", []),
        new(SupplyOrderReceiveNoLines, "A receive operation must include at least one line.", []),
        new(SupplyOrderReceivedQuantityNotWhole, "The received quantity of an entity-tracked article must be a positive whole number.", []),

        new(SettingRetentionOutOfRange, "A retention value is outside the allowed range.", ["key", "minDays", "maxDays"]),
        new(SettingKeyUnknown, "The setting key is not one of the known keys.", ["key"]),
        new(SettingScopeUnknown, "The event type of the setting scope is not one of the known types.", ["scope"]),
        new(SettingScopeNotAllowed, "The setting takes no scope.", ["key"]),
        new(SettingDataLossNotAcknowledged, "The retention would delete existing data; set acknowledgeDataLoss to confirm.", ["days"]),
        new(SettingEventTypeUnknown, "The integration event type is not one of the known routing keys.", []),

        new(MeasureMassUnitNotSupported, "The mass unit is not supported.", ["unit", "units"]),
        new(MeasureLengthUnitNotSupported, "The length unit is not supported.", ["unit", "units"]),
        new(MeasureVolumeUnitNotSupported, "The volume unit is not supported.", ["unit", "units"]),
    ];
}
