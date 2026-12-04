using Fargo.Core.Informations;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Fargo.Infrastructure.Persistence.ValueConverters;

public class UnitValueScoreIntConverter()
    : ValueConverter<UnitValueScore, int>(x => x.Value, x => new UnitValueScore(x));
