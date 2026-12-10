using Fargo.Core.Identity.Credentials;
using Fargo.Core.Identity.Tokens;
using Fargo.Core.Informations;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using System.Drawing;
using UnitsNet;

namespace Fargo.Infrastructure.Persistence.ValueConverters;

// EF Core's HaveConversion<T>() takes a type with a parameterless constructor, not an instance, so each mapped
// type needs its own class. They are kept together here. Reading goes through the domain constructor, so a stored
// value that breaks a rule fails when it is loaded.

public class NameStringConverter() : ValueConverter<Name, string>(x => x.Value, x => new Name(x));

public class DescriptionStringConverter() : ValueConverter<Description, string>(x => x.Value, x => new Description(x));

public class NameidStringConverter() : ValueConverter<Nameid, string>(x => x.Value, x => new Nameid(x));

public class FirstNameStringConverter() : ValueConverter<FirstName, string>(x => x.Value, x => new FirstName(x));

public class LastNameStringConverter() : ValueConverter<LastName, string>(x => x.Value, x => new LastName(x));

public class ExternalIdStringConverter() : ValueConverter<ExternalId, string>(x => x.Value, x => new ExternalId(x));

public class PasswordHashStringConverter() : ValueConverter<PasswordHash, string>(x => x.Value, x => new(x));

public class TokenHashStringConverter() : ValueConverter<TokenHash, string>(x => x.Value, x => new(x));

public class UnitValueScoreIntConverter() : ValueConverter<UnitValueScore, int>(x => x.Value, x => new UnitValueScore(x));

public class ColorArgbConverter() : ValueConverter<Color, int>(x => x.ToArgb(), x => Color.FromArgb(x));

// Amount is the base unit; Value would silently drop the unit.
public class ScalarDoubleConverter() : ValueConverter<Scalar, double>(x => x.Amount, x => Scalar.FromAmount(x));
