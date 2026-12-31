# Error codes

Every error response of the Fargo API is a [problem details](https://www.rfc-editor.org/rfc/rfc9457)
body. Besides the English `title` and `detail`, it carries extensions that let a client word the
error itself, for example in the user's language:

| Extension | Content |
| --- | --- |
| `errorCode` | A stable code from the table below. Every error response has one. |
| `parameters` | The values the code reports, by name, when it has any. They never hold data from entities the caller cannot access. |
| `errorType` | The coarse kind of error (`FargoErrorType`), when the error has one. |
| `errorDetails` | For an invalid request body, one entry per invalid field: `field` (a path below the body, such as `dimension.lengthX`), `code` and `parameters`. The `errors` map keeps the English message per field. |
| `traceId` | Identifies the request in the server logs. |

Example:

```json
{
  "status": 409,
  "title": "Conflict.",
  "detail": "The external id '1234' is already assigned to another article.",
  "errorType": 7,
  "errorCode": "Article.ExternalIdInUse",
  "parameters": { "externalId": "1234" },
  "traceId": "00-6f1c..."
}
```

## Rules

- A code is named `Area.Problem`. It is never renamed and never reused; a retired code stays listed.
- New codes are added without a new API version. A client that meets a code it does not know falls back
  to `errorType` and the HTTP status, and shows `detail` only as the last resort.
- An error whose throw site has no specific code yet reports the generic code of its error type
  (`Generic.*`).
- The list is also available from `GET /v1/metadata/error-codes`.

## Codes

| Code | Meaning | Parameters |
| --- | --- | --- |
| `Generic.Error` | An error with no more specific code. | - |
| `Generic.InvalidOperation` | The operation is not allowed in the current state; no more specific code yet. | - |
| `Generic.EntityNotFound` | An entity was not found; no more specific code yet. | - |
| `Generic.PermissionDenied` | The caller lacks a permission; no more specific code yet. | - |
| `Generic.AccessDenied` | The caller has no access to an entity; no more specific code yet. | - |
| `Generic.InvalidCredentials` | The credentials were rejected; no more specific code yet. | - |
| `Generic.NotAuthorized` | The caller is not authorized; no more specific code yet. | - |
| `Generic.Conflict` | The request conflicts with the current data; no more specific code yet. | - |
| `Request.Invalid` | The request could not be read, for example malformed JSON. | - |
| `Request.SortFieldInvalid` | A list cannot be sorted by the requested field. | `field`, `allowedFields` |
| `Request.EventTypeNeedsSingleKind` | The event type filter can only be used with exactly one event kind. | - |
| `Value.Invalid` | A value is not valid for its field. | `type` |
| `Value.NotString` | A value must be text. | `type` |
| `Value.NotInteger` | A value must be a whole number. | `type` |
| `Value.MeasureInvalid` | A measure must be a number and a unit, such as "2.5 kg". | `type`, `units` |
| `Value.MeasureUnitInvalid` | The unit of a measure is not one of the accepted units. | `type`, `unit`, `units` |
| `Value.ColorInvalid` | A color must be # and six hexadecimal digits. | - |
| `Value.ScalarInvalid` | A quantity must be a number. | - |
| `Actor.NotFound` | The caller's actor does not exist or is inactive. | `actorType` |
| `Actor.PermissionDenied` | The caller lacks the permission the operation needs. | `actionType` |
| `Actor.AccessDenied` | The caller has no access to the partitions of an entity. | `entityType` |
| `Actor.NoPartitionAccess` | The caller has no partition to put a new entity in. | - |
| `Actor.GlobalPartitionRequired` | The global partition cannot be removed from an actor. | - |
| `Actor.CannotChangeOwnPermissions` | An actor cannot change its own permissions. | - |
| `Actor.PermissionChangeEmpty` | A permission change must add or remove at least one permission. | - |
| `Actor.PermissionChangeConflicting` | A permission cannot be added and removed in the same request. | `permissions` |
| `Actor.ChangeConflicting` | A user group or partition cannot be added and removed in the same request. | - |
| `Actor.UserGroupChangeEmpty` | A user group change must add or remove at least one user group. | - |
| `Actor.PartitionChangeEmpty` | A partition change must add or remove at least one partition. | - |
| `Actor.SystemCannotBeModified` | The built-in System actor cannot be modified or deleted. | - |
| `Actor.NotSystem` | The operation can only be performed by the built-in System actor. | - |
| `Entity.NotFound` | An entity does not exist or the caller cannot see it. | `entityType` |
| `Entity.PartitionLimitExceeded` | An entity cannot belong to more than the allowed number of partitions. | `max` |
| `Identity.InvalidCredentials` | The user name or password is wrong. | - |
| `Identity.PasswordChangeRequired` | The user must change the password before signing in. | - |
| `Identity.TooManyAttempts` | Too many sign-in attempts; wait before trying again. | `retryAfterSeconds` |
| `Idempotency.KeyReused` | The idempotency key was already used for a different request. | - |
| `Idempotency.KeyEmpty` | The idempotency key cannot be the empty GUID. | - |
| `Concurrency.Conflict` | The data was changed by someone else; read it again and retry. | - |
| `Data.AlreadyExists` | A value that must be unique is already used. | - |
| `Service.Unavailable` | A service the API depends on is not available. | - |
| `ServiceAccount.ClientIdInUse` | The client id is already used by another service account. | `clientId` |
| `Article.KitWithoutComponents` | A kit needs at least one component. | - |
| `Article.KitComponentsTrackedDifferently` | All components of a kit must have the same tracking mode. | - |
| `Article.TrackingModeInvalid` | The tracking mode is not one of the known values. | `trackingMode` |
| `Article.Inactive` | An inactive article cannot be used for this. | - |
| `Article.GlobalPartitionRequired` | The global partition cannot be removed from an article. | - |
| `Article.ContainerMaxMassNotPositive` | The maximum mass of a container must be greater than zero. | - |
| `Article.ContainerMaxVolumeNotPositive` | The maximum volume of a container must be greater than zero. | - |
| `Article.ContainerAllowedArticleRepeated` | An article is already among the container's allowed articles. | - |
| `Article.ContainerAllowsItself` | A container cannot allow itself as one of its contents. | - |
| `Article.ContainerMaxQuantityNotEntityTracked` | A maximum quantity is only allowed for an entity-tracked allowed article. | - |
| `Article.KitContainsItself` | A kit cannot contain itself. | - |
| `Article.PackReferencesItself` | A pack cannot be made of itself. | - |
| `Article.PackTrackingModeNotAllowed` | A pack can only be tracked differently from its source to make an entity-tracked pack of an event-tracked source. | - |
| `Article.VariationOfContainerNotAllowed` | A container article cannot have variations; create another container article instead. | - |
| `Article.KitComponentRepeated` | An article appears more than once among the kit's components. | - |
| `Article.ComponentQuantityNotWhole` | An entity-tracked article in a pack or kit needs a whole-number quantity. | - |
| `Article.HasItems` | The article has items, so it cannot be deleted. | - |
| `Article.IsDependency` | Another article is built from this one, so it cannot be deleted. | - |
| `Article.ExternalIdInUse` | The external id is already used by another article. | `externalId` |
| `Partition.GlobalHasNoParent` | The global partition cannot have a parent. | - |
| `Partition.OwnParent` | A partition cannot be its own parent. | - |
| `Partition.GlobalCannotBeDeleted` | The global partition cannot be deleted. | - |
| `Partition.CircularHierarchy` | The new parent is below the partition, which would make a loop. | - |
| `Partition.HasChildren` | The partition has child partitions, so it cannot be deleted. | - |
| `Partition.ParentRequired` | No parent partition was given and the caller cannot access the default global partition. | - |
| `Partition.LimitReached` | The maximum number of partitions has been reached. | `max` |
| `User.NameidInUse` | The Nameid is already used by another user. | `nameid` |
| `User.AdminCannotBeDeactivated` | The admin user cannot be deactivated. | - |
| `User.AdminPermissionCannotBeRevoked` | A permission cannot be revoked from the admin user. | `actionType` |
| `User.AdminPartitionMustBeGlobal` | The admin user can only be associated with the global partition. | - |
| `User.AdminGlobalAccessCannotBeRevoked` | The admin user cannot lose access to the global partition. | - |
| `User.AdminCannotBeDeleted` | The admin user cannot be deleted. | - |
| `User.AdminMustStayInAdministrators` | The admin user cannot be removed from the administrators user group. | - |
| `User.CannotDeleteSelf` | A user cannot delete itself. | - |
| `User.CannotResetOwnPassword` | An actor cannot reset its own password; it changes it through the identity endpoint. | - |
| `User.PasswordExpirationNegative` | The password expiration period cannot be negative. | - |
| `UserGroup.NameidInUse` | The Nameid is already used by another user group. | `nameid` |
| `UserGroup.AdministratorsGlobalAccessCannotBeRevoked` | The administrators user group cannot lose access to the global partition. | - |
| `UserGroup.AdministratorsPartitionMustBeGlobal` | The administrators user group can only be associated with the global partition. | - |
| `UserGroup.AdministratorsPermissionCannotBeRevoked` | A permission cannot be revoked from the administrators user group. | `actionType` |
| `UserGroup.AdministratorsCannotBeDeactivated` | The administrators user group cannot be deactivated. | - |
| `UserGroup.AdministratorsCannotBeDeleted` | The administrators user group cannot be deleted. | - |
| `UserGroup.AdministratorsCannotHaveParent` | The administrators user group cannot be placed inside another user group. | - |
| `UserGroup.OwnParent` | A user group cannot be its own parent. | - |
| `UserGroup.HasChildren` | The user group has child user groups, so it cannot be deleted. | - |
| `UserGroup.CircularHierarchy` | The new parent is below the user group, which would make a loop. | - |
| `Item.NotEntityTracked` | An item can only be created for an entity-tracked article. | - |
| `Item.OwnParent` | An item cannot be its own parent container. | - |
| `Item.NotAContainer` | The item is not a container item. | - |
| `Item.NotInContainer` | The item is not inside a container. | - |
| `Item.FixedCannotMove` | A fixed item cannot be moved into or out of a container. | - |
| `Item.ConsumedIntoItself` | An item cannot be consumed into itself. | - |
| `Item.NotActive` | The operation needs an active item. | `status` |
| `Item.FixedCannotBeConsumed` | A fixed item cannot be consumed. | - |
| `Item.NotConsumed` | Only a consumed item can be restored. | `status` |
| `Item.ConsumedCannotBeChanged` | A consumed item cannot be changed until it is restored by disassembly. | - |
| `Item.GlobalPartitionRequired` | The global partition cannot be removed from an item. | - |
| `Item.CircularContainment` | The new parent container is inside the item, which would make a loop. | - |
| `Item.ArticleNotAllowedInContainer` | The container does not allow the article of the item. | - |
| `Item.ContainerMaxQuantityExceeded` | The container would hold more of the article than its maximum quantity. | `maxQuantity` |
| `Item.ContainerMaxMassExceeded` | The container would hold more than its maximum mass. | `maxMass`, `unit`, `unknownCount` |
| `Item.ContainerMaxVolumeExceeded` | The container would hold more than its maximum volume. | `maxVolume`, `unit`, `unknownCount` |
| `Item.ProducedAtInFuture` | The production date is in the future. | `producedAt` |
| `Item.ProducedAtAmbiguous` | Give either the production date or producedNow, not both. | - |
| `Item.NameTooLong` | The item name is longer than the maximum length. | - |
| `Assembly.NotKitOrPack` | Only a kit or a pack can be assembled or disassembled. | `articleType` |
| `Assembly.ComponentQuantityNotWhole` | A component needs a fractional quantity, so entity-tracked stock cannot be assembled. | - |
| `Assembly.UnitsNotWhole` | An entity-tracked kit or pack is assembled in whole units. | - |
| `Assembly.KitEventTracked` | An event-tracked kit is assembled through a stock event, not through items. | - |
| `Assembly.NoComponentItems` | At least one component item is required. | - |
| `Assembly.ComponentItemRepeated` | A component item is listed more than once. | - |
| `Assembly.ItemNotAComponent` | An item given is not an item of a component of the kit. | - |
| `Assembly.DifferentContainers` | All component items must be directly inside the same container. | - |
| `Assembly.ContainerNotEmpty` | A container item that still has contents cannot be consumed. | - |
| `Assembly.ComponentCountMismatch` | The number of items given for a component is not the number the kit needs. | `needed`, `given` |
| `Assembly.StockContainerRequired` | Converting event stock into a pack item needs the container the stock is in. | - |
| `Assembly.RestoreItemMismatch` | The item to restore is not a consumed pack item of this article. | - |
| `Stock.QuantityNotPositive` | The quantity must be greater than zero. | - |
| `Stock.HorizonCannotMoveBack` | The stock history horizon of an article cannot move back. | - |
| `Stock.CompactedEventCountNegative` | The number of compacted events cannot be negative. | - |
| `Stock.ArticleNotEventTracked` | Stock events only exist for an event-tracked article. | - |
| `Stock.SameContainer` | A stock move needs different origin and destination containers. | - |
| `Stock.OpeningBalanceInvalid` | An opening balance needs a non-zero, finite net quantity. | - |
| `Stock.Insufficient` | The container holds less of the article than needed. | `available`, `needed` |
| `Stock.BeforeHorizon` | The event is dated before the stock history horizon of the article. | `horizon` |
| `Stock.MoveContainersRequired` | A stock move needs an origin and a destination container. | - |
| `Stock.ContainerRequired` | Event-tracked stock must be inside a container. | - |
| `SupplyOrder.ArticleAlreadyOnOrder` | The article is already on the supply order. | - |
| `SupplyOrder.NotDraft` | Only a draft order can be placed. | `status` |
| `SupplyOrder.NoLines` | A supply order needs at least one line before it can be placed. | - |
| `SupplyOrder.NoReceivingContainer` | A supply order needs a receiving container before it can be placed or received. | - |
| `SupplyOrder.NotReceivable` | Stock cannot be received against an order in this status. | `status` |
| `SupplyOrder.NotCancellable` | An order in this status cannot be cancelled. | `status` |
| `SupplyOrder.NotClosable` | An order in this status cannot be closed. | `status` |
| `SupplyOrder.GlobalPartitionRequired` | The global partition cannot be removed from a supply order. | - |
| `SupplyOrder.ArticleNotOnOrder` | The article is not on the supply order. | - |
| `SupplyOrder.NotEditable` | An order in this status cannot be modified. | `status` |
| `SupplyOrder.ReceivedQuantityNotPositive` | The received quantity must be greater than zero. | - |
| `SupplyOrder.LineQuantityNotPositive` | The quantity of a supply order line must be greater than zero. | - |
| `SupplyOrder.OrderedQuantityNotWhole` | The ordered quantity of an entity-tracked article must be a whole number. | - |
| `SupplyOrder.ReceiveNoLines` | A receive operation must include at least one line. | - |
| `SupplyOrder.ReceivedQuantityNotWhole` | The received quantity of an entity-tracked article must be a positive whole number. | - |
| `Setting.RetentionOutOfRange` | A retention value is outside the allowed range. | `key`, `minDays`, `maxDays` |
| `Setting.KeyUnknown` | The setting key is not one of the known keys. | `key` |
| `Setting.ScopeUnknown` | The event type of the setting scope is not one of the known types. | `scope` |
| `Setting.ScopeNotAllowed` | The setting takes no scope. | `key` |
| `Setting.DataLossNotAcknowledged` | The retention would delete existing data; set acknowledgeDataLoss to confirm. | `days` |
| `Setting.EventTypeUnknown` | The integration event type is not one of the known routing keys. | |
| `Measure.MassUnitNotSupported` | The mass unit is not supported. | `unit`, `units` |
| `Measure.LengthUnitNotSupported` | The length unit is not supported. | `unit`, `units` |
| `Measure.VolumeUnitNotSupported` | The volume unit is not supported. | `unit`, `units` |
