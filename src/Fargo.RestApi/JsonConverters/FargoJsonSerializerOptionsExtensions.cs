using System.Text.Json;

namespace Fargo.RestApi.JsonConverters;

public static class FargoJsonSerializerOptionsExtensions
{
    public static JsonSerializerOptions AddFargoJsonConverters(this JsonSerializerOptions options)
    {
        options.Converters.Add(new NameJsonConverter());

        options.Converters.Add(new PasswordJsonConverter());

        options.Converters.Add(new DescriptionJsonConverter());

        options.Converters.Add(new LimitJsonConverter());

        options.Converters.Add(new PageJsonConverter());

        options.Converters.Add(new TokenJsonConverter());

        options.Converters.Add(new FirstNameJsonConverter());

        options.Converters.Add(new LastNameJsonConverter());

        options.Converters.Add(new NameidJsonConverter());

        options.Converters.Add(new MassJsonConverter());

        options.Converters.Add(new LengthJsonConverter());

        options.Converters.Add(new VolumeJsonConverter());

        options.Converters.Add(new DensityJsonConverter());

        options.Converters.Add(new ColorJsonConverter());

        options.Converters.Add(new ExternalIdJsonConverter());

        options.Converters.Add(new UnitValueScoreJsonConverter());

        options.Converters.Add(new ScalarJsonConverter());

        options.Converters.Add(new AuditValueJsonConverter());

        return options;
    }
}
