using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Components.Forms;

namespace Fargo.Web.Common;

/// <summary>
/// Validates some fields of a form model, for the Next button of a wizard: the open step is checked, the steps after
/// it are not, so their fields show no errors before the user reaches them.
/// </summary>
public static class StepValidation
{
    /// <returns>Whether the fields are valid. Their messages go to <paramref name="store"/>.</returns>
    public static bool Validate(EditContext editContext, ValidationMessageStore store, object model, IEnumerable<string> fields)
    {
        var names = fields.ToList();
        var valid = true;

        foreach (var name in names)
        {
            store.Clear(new FieldIdentifier(model, name));
        }

        foreach (var name in names)
        {
            var property = model.GetType().GetProperty(name);

            if (property is null)
            {
                continue;
            }

            var results = new List<ValidationResult>();
            var context = new ValidationContext(model) { MemberName = name };

            if (!Validator.TryValidateProperty(property.GetValue(model), context, results))
            {
                valid = false;
                store.Add(new FieldIdentifier(model, name), results.Select(r => r.ErrorMessage ?? string.Empty));
            }
        }

        if (model is IValidatableObject validatable)
        {
            foreach (var result in validatable.Validate(new ValidationContext(model)))
            {
                foreach (var member in result.MemberNames.Where(names.Contains))
                {
                    valid = false;
                    store.Add(new FieldIdentifier(model, member), result.ErrorMessage ?? string.Empty);
                }
            }
        }

        editContext.NotifyValidationStateChanged();

        return valid;
    }
}
