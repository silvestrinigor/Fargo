using Fargo.Core.Informations;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Fargo.Infrastructure.Persistence.ValueConverters;

public class ExternalIdStringConverter()
    : ValueConverter<ExternalId, string>(x => x.Value, x => new ExternalId(x));
