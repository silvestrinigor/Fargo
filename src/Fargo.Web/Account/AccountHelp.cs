using Fargo.Web.Common;

namespace Fargo.Web.Account;

/// <summary>
/// The explanations behind the information buttons of the account page.
/// </summary>
public static class AccountHelp
{
    public static readonly HelpTopic Profile = new("Your account",
    [
        "This is who the system knows you as. Your username identifies you when you sign in and in the history of what changed.",
        "Permissions say what you may do, and partitions say which parts of the data you can reach. Both come from your user and your user groups, and an administrator manages them.",
        "To change your name or description, ask an administrator."
    ]);

    public static readonly HelpTopic Password = new("Changing your password",
    [
        $"A password has {PasswordRules.Summary}",
        "You must enter your current password. After the change, every session you have is signed out, this one included, and you sign in again with the new password."
    ]);
}
