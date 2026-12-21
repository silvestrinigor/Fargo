using Fargo.Application.Commands.Articles;
using Fargo.Application.Commands.Identity;
using Fargo.Application.Commands.Initialization;
using Fargo.Application.Commands.Items;
using Fargo.Application.Commands.Partitions;
using Fargo.Application.Commands.ServiceAccounts;
using Fargo.Application.Commands.Settings;
using Fargo.Application.Commands.Stock;
using Fargo.Application.Commands.SupplyOrders;
using Fargo.Application.Commands.UserGroups;
using Fargo.Application.Commands.Users;
using Fargo.Core.Audits;

namespace Fargo.Application.Auditing;

/// <remarks>
/// The mapping is explicit and total: an unmapped command throws, so a new command cannot be
/// audited with a silently defaulted classification. Each command has its own <see cref="AuditLogType"/>.
/// </remarks>
public static class AuditLogTypeResolver
{
    private static readonly Dictionary<Type, AuditLogType> map = new()
    {
        // Articles
        [typeof(ArticleCreateCommand)] = AuditLogType.ArticleCreate,
        [typeof(ArticleCreateVariationCommand)] = AuditLogType.ArticleCreateVariation,
        [typeof(ArticleCreatePackCommand)] = AuditLogType.ArticleCreatePack,
        [typeof(ArticleCreateKitCommand)] = AuditLogType.ArticleCreateKit,
        [typeof(ArticleCreateContainerCommand)] = AuditLogType.ArticleCreateContainer,
        [typeof(ArticleUpdateCommand)] = AuditLogType.ArticleUpdate,
        [typeof(ArticleSetActiveCommand)] = AuditLogType.ArticleSetActive,
        [typeof(ArticleSetPartitionsCommand)] = AuditLogType.ArticleSetPartitions,
        [typeof(ArticleDeleteCommand)] = AuditLogType.ArticleDelete,

        // Items
        [typeof(ItemCreateCommand)] = AuditLogType.ItemCreate,
        [typeof(ItemAssembleCommand)] = AuditLogType.ItemAssemble,
        [typeof(ItemDisassembleCommand)] = AuditLogType.ItemDisassemble,
        [typeof(ItemSetPartitionsCommand)] = AuditLogType.ItemSetPartitions,
        [typeof(ItemSetLocationCommand)] = AuditLogType.ItemSetLocation,
        [typeof(ItemRemoveFromContainerCommand)] = AuditLogType.ItemRemoveFromContainer,
        [typeof(ItemDeleteCommand)] = AuditLogType.ItemDelete,
        [typeof(ItemSetLostCommand)] = AuditLogType.ItemSetLost,
        [typeof(ItemSetFixedCommand)] = AuditLogType.ItemSetFixed,
        [typeof(ItemUpdateCommand)] = AuditLogType.ItemUpdate,

        // Partitions
        [typeof(PartitionCreateCommand)] = AuditLogType.PartitionCreate,
        [typeof(PartitionUpdateCommand)] = AuditLogType.PartitionUpdate,
        [typeof(PartitionSetParentCommand)] = AuditLogType.PartitionSetParent,
        [typeof(PartitionDeleteCommand)] = AuditLogType.PartitionDelete,

        // Users
        [typeof(UserCreateCommand)] = AuditLogType.UserCreate,
        [typeof(UserUpdateCommand)] = AuditLogType.UserUpdate,
        [typeof(UserSetActiveCommand)] = AuditLogType.UserSetActive,
        [typeof(UserSetPermissionsCommand)] = AuditLogType.UserSetPermissions,
        [typeof(UserSetUserGroupsCommand)] = AuditLogType.UserSetUserGroups,
        [typeof(UserSetPartitionsCommand)] = AuditLogType.UserSetPartitions,
        [typeof(UserResetPasswordCommand)] = AuditLogType.UserResetPassword,
        [typeof(UserSetPasswordExpirationCommand)] = AuditLogType.UserSetPasswordExpiration,
        [typeof(UserRemovePasswordExpirationCommand)] = AuditLogType.UserRemovePasswordExpiration,
        [typeof(UserDeleteCommand)] = AuditLogType.UserDelete,

        // User groups
        [typeof(UserGroupCreateCommand)] = AuditLogType.UserGroupCreate,
        [typeof(UserGroupUpdateCommand)] = AuditLogType.UserGroupUpdate,
        [typeof(UserGroupSetActiveCommand)] = AuditLogType.UserGroupSetActive,
        [typeof(UserGroupSetPermissionsCommand)] = AuditLogType.UserGroupSetPermissions,
        [typeof(UserGroupSetPartitionsCommand)] = AuditLogType.UserGroupSetPartitions,
        [typeof(UserGroupSetParentCommand)] = AuditLogType.UserGroupSetParent,
        [typeof(UserGroupRemoveParentCommand)] = AuditLogType.UserGroupRemoveParent,
        [typeof(UserGroupDeleteCommand)] = AuditLogType.UserGroupDelete,

        // Service accounts
        [typeof(ServiceAccountCreateCommand)] = AuditLogType.ServiceAccountCreate,
        [typeof(ServiceAccountUpdateCommand)] = AuditLogType.ServiceAccountUpdate,
        [typeof(ServiceAccountSetActiveCommand)] = AuditLogType.ServiceAccountSetActive,
        [typeof(ServiceAccountSetPermissionsCommand)] = AuditLogType.ServiceAccountSetPermissions,
        [typeof(ServiceAccountSetPartitionsCommand)] = AuditLogType.ServiceAccountSetPartitions,
        [typeof(ServiceAccountDeleteCommand)] = AuditLogType.ServiceAccountDelete,
        [typeof(ServiceAccountRotateSecretCommand)] = AuditLogType.ServiceAccountRotateSecret,

        // Identity
        [typeof(IdentityLoginCommand)] = AuditLogType.IdentityLogin,
        [typeof(IdentityLogoutCommand)] = AuditLogType.IdentityLogout,
        [typeof(IdentityRefreshCommand)] = AuditLogType.IdentityRefresh,
        [typeof(IdentityPasswordChangeCommand)] = AuditLogType.IdentityPasswordChange,
        [typeof(ServiceTokenCommand)] = AuditLogType.ServiceToken,

        // System
        [typeof(InitializeSystemCommand)] = AuditLogType.InitializeSystem,
        [typeof(SettingSetCommand)] = AuditLogType.SettingSet,
        [typeof(EventPublicationSetCommand)] = AuditLogType.EventPublicationSet,

        // Supply orders
        [typeof(SupplyOrderCreateCommand)] = AuditLogType.SupplyOrderCreate,
        [typeof(SupplyOrderAddLineCommand)] = AuditLogType.SupplyOrderAddLine,
        [typeof(SupplyOrderChangeLineQuantityCommand)] = AuditLogType.SupplyOrderChangeLineQuantity,
        [typeof(SupplyOrderRemoveLineCommand)] = AuditLogType.SupplyOrderRemoveLine,
        [typeof(SupplyOrderSetReceivingContainerCommand)] = AuditLogType.SupplyOrderSetReceivingContainer,
        [typeof(SupplyOrderPlaceCommand)] = AuditLogType.SupplyOrderPlace,
        [typeof(SupplyOrderReceiveCommand)] = AuditLogType.SupplyOrderReceive,
        [typeof(SupplyOrderCancelCommand)] = AuditLogType.SupplyOrderCancel,
        [typeof(SupplyOrderCloseCommand)] = AuditLogType.SupplyOrderClose,

        // Event-tracked stock
        [typeof(StockAddCommand)] = AuditLogType.StockAdd,
        [typeof(StockRemoveCommand)] = AuditLogType.StockRemove,
        [typeof(StockMoveCommand)] = AuditLogType.StockMove,
        [typeof(StockMarkLostCommand)] = AuditLogType.StockMarkLost,
        [typeof(StockMarkFoundCommand)] = AuditLogType.StockMarkFound,
        [typeof(StockAssembleCommand)] = AuditLogType.StockAssemble,
        [typeof(StockDisassembleCommand)] = AuditLogType.StockDisassemble,
    };

    /// <exception cref="NotSupportedException">
    /// <paramref name="commandType"/> has no mapping.
    /// </exception>
    public static AuditLogType Resolve(Type commandType)
    {
        ArgumentNullException.ThrowIfNull(commandType);

        if (map.TryGetValue(commandType, out var auditLogType))
        {
            return auditLogType;
        }

        throw new NotSupportedException(
            $"No {nameof(AuditLogType)} is mapped for command type '{commandType.FullName}'. " +
            $"Add an entry to {nameof(AuditLogTypeResolver)}.");
    }
}
