using Fargo.Web.Localization;
using System.Globalization;
using System.Resources;

namespace Fargo.Web.Resources;

/// <summary>
/// The form validation messages, from <c>Resources/ValidationText.resx</c>, as static properties so
/// `DataAnnotations` attributes can use them (`ErrorMessageResourceType = typeof(ValidationText)`).
/// </summary>
/// <remarks>
/// Each property reads the current UI culture, so a message follows the user's language.
/// </remarks>
public static class ValidationText
{
    private static readonly ResourceManager Resources = new("Fargo.Web.Resources.ValidationText", typeof(ValidationText).Assembly);

    /// <summary>The message of <paramref name="key"/>, or the key itself when it is missing.</summary>
    public static string Get(string key)
        => PseudoLocalization.Apply(Resources.GetString(key, CultureInfo.CurrentUICulture) ?? key);

    public static string Format(string key, params object[] arguments)
        => string.Format(CultureInfo.CurrentCulture, Get(key), arguments);

    public static string NameRequired => Get(nameof(NameRequired));

    public static string NameTooLong => Get(nameof(NameTooLong));

    public static string DescriptionTooLong => Get(nameof(DescriptionTooLong));

    public static string ExternalIdTooLong => Get(nameof(ExternalIdTooLong));

    public static string ShelfLifeRange => Get(nameof(ShelfLifeRange));

    public static string UnitValueScoreRange => Get(nameof(UnitValueScoreRange));

    public static string ColorFormat => Get(nameof(ColorFormat));

    public static string TrackingModeRequired => Get(nameof(TrackingModeRequired));

    public static string SourceVariationRequired => Get(nameof(SourceVariationRequired));

    public static string SourcePackRequired => Get(nameof(SourcePackRequired));

    public static string PackQuantityPositive => Get(nameof(PackQuantityPositive));

    public static string KitComponentsRequired => Get(nameof(KitComponentsRequired));

    public static string KitQuantityPositive => Get(nameof(KitQuantityPositive));

    public static string KitEntityQuantityWhole => Get(nameof(KitEntityQuantityWhole));

    public static string PackEntityQuantityWhole => Get(nameof(PackEntityQuantityWhole));

    public static string VariationOfContainer => Get(nameof(VariationOfContainer));

    public static string KitSameTracking => Get(nameof(KitSameTracking));

    public static string AllowedMaxQuantityEntityOnly => Get(nameof(AllowedMaxQuantityEntityOnly));

    public static string AllowedMaxQuantityPositive => Get(nameof(AllowedMaxQuantityPositive));

    public static string MeasureInvalid => Get(nameof(MeasureInvalid));

    public static string UsernameRequired => Get(nameof(UsernameRequired));

    public static string PasswordRequired => Get(nameof(PasswordRequired));
    public static string CurrentPasswordRequired => Get(nameof(CurrentPasswordRequired));

    public static string NewPasswordRequired => Get(nameof(NewPasswordRequired));

    public static string NameidRequired => Get(nameof(NameidRequired));

    public static string NameidFormat => Get(nameof(NameidFormat));

    public static string FirstNameTooLong => Get(nameof(FirstNameTooLong));

    public static string LastNameTooLong => Get(nameof(LastNameTooLong));

    public static string NameCannotBeCleared => Get(nameof(NameCannotBeCleared));

    public static string UserPasswordLength => Get(nameof(UserPasswordLength));

    public static string PasswordExpirationRange => Get(nameof(PasswordExpirationRange));

    public static string ArticleRequired => Get(nameof(ArticleRequired));

    public static string KitArticleRequired => Get(nameof(KitArticleRequired));

    public static string KitItemsRequired => Get(nameof(KitItemsRequired));
    public static string ContainerRequired => Get(nameof(ContainerRequired));
    public static string ParentPartitionRequired => Get(nameof(ParentPartitionRequired));

    public static string StockEventArticleRequired => Get(nameof(StockEventArticleRequired));

    public static string StockEventArticleNotEventTracked => Get(nameof(StockEventArticleNotEventTracked));

    public static string StockEventQuantityPositive => Get(nameof(StockEventQuantityPositive));

    public static string StockEventContainerRequired => Get(nameof(StockEventContainerRequired));

    public static string StockEventDestinationRequired => Get(nameof(StockEventDestinationRequired));

    public static string StockEventSameContainer => Get(nameof(StockEventSameContainer));

    public static string StockEventDateRequired => Get(nameof(StockEventDateRequired));
}
