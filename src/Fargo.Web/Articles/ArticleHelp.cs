using Fargo.Web.Common;

namespace Fargo.Web.Articles;

/// <summary>
/// The explanations behind the information buttons of the Articles page. The view and the edit form share them.
/// </summary>
/// <remarks>
/// Kept in line with <c>docs/concepts/articles-and-items.md</c> and <c>docs/concepts/partitions.md</c>.
/// </remarks>
public static class ArticleHelp
{
    public static readonly HelpTopic List = new("Articles",
    [
        "An article is a product definition: what every unit of a product has in common. It is not a physical thing on a shelf; the physical units are its items or its stock.",
        "The search matches the name and the description. The icon before a name shows the type of the article, and \"Inactive\" marks an article that can no longer get new items or stock.",
        "You only see the articles of the partitions you can access."
    ]);

    public static readonly HelpTopic General = new("General",
    [
        "Type says how the article relates to others: Default is a plain product, Variation derives from another article, Pack holds a quantity of another article, Kit is made of several articles, and Container holds other items.",
        "Tracking says how stock is recorded. Entity: every unit is its own item, with its own location and history. Event: only quantities are recorded, as movements in and out of containers, which suits bulk goods. Type and tracking are chosen when the article is created and cannot change.",
        "The external id is the identifier another system uses for the article, such as a barcode or an ERP key. It is unique among articles.",
        "The unit value score, from 1 to 10, is the relative value of one unit. It is abstract: money or any criterion you choose, not a priority."
    ]);

    public static readonly HelpTopic Create = new("Creating an article",
    [
        "This creates a default article: a plain product definition. Only the name is required. The tracking mode and the color are chosen here because they cannot be changed later.",
        "Description, mass, dimensions, shelf life and the unit value score are added afterwards: open the article and select Edit.",
        "Variations, packs, kits and containers will be created from here later."
    ]);

    public static readonly HelpTopic Tracking = new("Tracking",
    [
        "Entity: every physical unit is its own item, with its own location and movement history. Use it for goods you control one by one, such as serialized or valuable goods.",
        "Event: no items are kept; stock is recorded as quantities moving in and out of containers. Use it for bulk or fungible goods, such as screws or sand, or volumes too high to track one by one.",
        "The tracking mode cannot be changed after the article is created."
    ]);

    public static readonly HelpTopic Color = new("Color",
    [
        "The color of the product itself, as # and six hexadecimal digits. Pick it in the color selector or type the code.",
        "It is article data, for example to tell variants apart; it does not change how the article works. It can be set only when the article is created."
    ]);

    public static readonly HelpTopic PartitionsCreate = new("Partitions of a new article",
    [
        "The partitions decide who can see and use the article. You can only choose partitions you have access to.",
        "Leave the list empty to let Fargo choose: the article goes into the partitions granted to you directly (for a user, also through your groups), not the ones you reach below them."
    ]);

    public static readonly HelpTopic Composition = new("Composition",
    [
        "A pack holds a fixed quantity of another article, for example a box of 100 bolts. A kit is made of several articles in given quantities. A variation derives from another article, such as another finish of the same product.",
        "A container is an article whose items can hold other items, such as a bin or a pallet. It can limit the mass and volume it holds and the articles allowed inside.",
        "The composition is set when the article is created and cannot be changed here. Select a name to open that article."
    ]);

    public static readonly HelpTopic Partitions = new("Partitions",
    [
        "A partition is a node in a tree that scopes data, such as a region, a warehouse or a department. The global partition is the root of the tree.",
        "Entities such as articles and items belong to one or more partitions, and users, user groups and service accounts are given access to partitions. That access decides which entities they can see and change.",
        "Access flows from a partition to everything below it, never up or sideways: access to \"Warehouse A\" reaches its sub-partitions, but not \"Warehouse B\" or the global partition.",
        "An article that belongs to no partition is not restricted: everyone who can read articles sees it. Changing the partitions of an article changes who can see and use it."
    ]);

    public static readonly HelpTopic PartitionsEdit = new("Changing partitions",
    [
        "Remove a partition with the button next to its name, or search for one to add. You can only add partitions you have access to.",
        "Saving changes who can see and use the article: users without access to any of its partitions stop seeing it."
    ]);

    public static readonly HelpTopic Physical = new("Physical",
    [
        "Mass and lengths are a number and a unit, for example \"2.5 kg\" or \"10 cm\". Mass units: mg, g, kg, t, oz, lb. Length units: mm, cm, m, in, ft.",
        "The volume of one unit is its three lengths multiplied; it is unknown while any length is missing. Containers use mass and volume to check what fits inside.",
        "The shelf life is how long a unit lasts. An item produced on a date expires on that date plus the shelf life. Without a shelf life, items never expire."
    ]);

    public static readonly HelpTopic Stock = new("Stock",
    [
        "Active is the stock in use. Lost is the stock marked as lost, together with what is inside lost containers. Mass and volume are the totals of each, and stay empty when the article has no mass or no lengths.",
        "For an entity-tracked article the figures count its items. For an event-tracked article they are the balance of the quantities that came in and went out.",
        "Stock changes through stock and item operations, not by editing the article."
    ]);
}