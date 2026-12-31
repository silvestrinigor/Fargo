namespace Fargo.Web.Resources;

// Marker types for the resource files next to them: IStringLocalizer<ArticleText> reads Resources/ArticleText.resx
// (and ArticleText.{culture}.resx once translations exist). One file per area keeps each reviewable. Keys are
// Area_Element_Meaning, never the English text, so rewording English does not rename keys.

/// <summary>Buttons, states and messages shared by every screen.</summary>
public sealed class CommonText;

/// <summary>The header, the navigation and the create dialog.</summary>
public sealed class LayoutText;

/// <summary>Sign-in, home, error and not-found pages.</summary>
public sealed class PageText;

/// <summary>The articles list, details, edit form, create wizard and their help texts.</summary>
public sealed class ArticleText;

/// <summary>References to entities the user cannot see, and partitions.</summary>
public sealed class ReferenceText;

/// <summary>Messages for the error codes of the API (<c>ApiError_{code}</c>) and their fallbacks.</summary>
public sealed class ApiErrorText;
/// <summary>The account page and the page that renews an expired password.</summary>
public sealed class AccountText;

/// <summary>The preferences page, where the user picks the appearance mode.</summary>
public sealed class PreferencesText;

/// <summary>The partitions tree, details, edit form, create form and their help texts.</summary>
public sealed class PartitionText;

/// <summary>The labels of the permissions and the permission editor.</summary>
public sealed class PermissionText;

/// <summary>The users and user groups page, their forms and their help texts.</summary>
public sealed class UserText;

/// <summary>The items page, its forms and its help texts.</summary>
public sealed class ItemText;

/// <summary>The supply orders page, its forms, its receive dialog and their help texts.</summary>
public sealed class SupplyOrderText;

/// <summary>The service accounts page, its forms and its help texts.</summary>
public sealed class ServiceAccountText;

/// <summary>The shared history topic that lists an entity's events.</summary>
public sealed class HistoryText;

/// <summary>The system settings page.</summary>
public sealed class SystemText;

/// <summary>The AI chat assistant panel and page.</summary>
public sealed class ChatText;

/// <summary>The Entities explorer: its filter form and result list.</summary>
public sealed class EntitiesText;

/// <summary>The Events explorer: its filter form, entity picker and result list.</summary>
public sealed class EventsText;

/// <summary>The Audit explorer: its filter form, actor picker, result list and details dialog.</summary>
public sealed class AuditText;
