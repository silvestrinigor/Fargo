using Microsoft.AspNetCore.Components.Forms;

namespace Fargo.Web.Common;

/// <summary>
/// Shows the validation errors of an API response on the fields of a form.
/// </summary>
public static class ServerValidation
{
    /// <summary>
    /// Puts each error on the form field it names and returns the messages that name no field, for the top of the form.
    /// </summary>
    /// <remarks>
    /// The API names fields like <c>Name</c>, <c>Dimension.LengthX</c> or <c>$.mass</c>: the last segment is matched
    /// with a property of <paramref name="model"/>, ignoring case. <paramref name="aliases"/> maps an API name to a
    /// property whose name differs, such as <c>ShelfLife</c> to <c>ShelfLifeDays</c>.
    /// </remarks>
    public static List<string> Apply(
        EditContext editContext,
        ValidationMessageStore store,
        object model,
        IReadOnlyDictionary<string, IReadOnlyList<string>>? errors,
        IReadOnlyDictionary<string, string>? aliases = null)
    {
        store.Clear();

        var unmatched = new List<string>();

        foreach (var (key, messages) in errors ?? new Dictionary<string, IReadOnlyList<string>>())
        {
            var name = key.Split('.', '[').LastOrDefault(s => s.Length > 0 && s != "$") ?? key;

            if (aliases is not null)
            {
                foreach (var (from, to) in aliases)
                {
                    if (string.Equals(from, name, StringComparison.OrdinalIgnoreCase))
                    {
                        name = to;
                    }
                }
            }

            var property = model.GetType().GetProperties()
                .FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));

            if (property is null)
            {
                unmatched.AddRange(messages);
            }
            else
            {
                store.Add(new FieldIdentifier(model, property.Name), messages);
            }
        }

        editContext.NotifyValidationStateChanged();

        return unmatched;
    }
}
