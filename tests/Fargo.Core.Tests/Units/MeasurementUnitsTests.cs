using Fargo.Core.Common;
using Fargo.Core.Entities.Articles;
using Fargo.Core.Exceptions.Units;
using Fargo.Core.Informations;
using Fargo.Core.Units;
using UnitsNet;
using UnitsNet.Units;

namespace Fargo.Core.Tests.Units;

public class MeasurementUnitsTests
{
    [Fact]
    public void MassFactors_MatchUnitsNet()
    {
        foreach (var unit in MeasurementUnits.Mass)
        {
            Assert.Equal(Mass.From(1, unit.UnitsNetUnit).Grams, unit.GramsPerUnit, 9);
        }
    }

    [Fact]
    public void LengthFactors_MatchUnitsNet()
    {
        foreach (var unit in MeasurementUnits.Length)
        {
            Assert.Equal(Length.From(1, unit.UnitsNetUnit).Millimeters, unit.MillimetersPerUnit, 9);
        }
    }

    [Fact]
    public void VolumeFactors_MatchUnitsNet()
    {
        foreach (var unit in MeasurementUnits.Volume)
        {
            Assert.Equal(Volume.From(1, unit.UnitsNetUnit).CubicMillimeters, unit.CubicMillimetersPerUnit, 6);
        }
    }

    [Fact]
    public void EveryEnumMember_HasExactlyOneDefinition()
    {
        Assert.Equal(Enum.GetValues<VolumeUnitType>().Order(), MeasurementUnits.Volume.Select(u => u.Type).Order());
        Assert.Equal(MeasurementUnits.Volume.Count, MeasurementUnits.Volume.Select(u => u.Abbreviation).Distinct().Count());
        Assert.Equal(Enum.GetValues<MassUnitType>().Order(), MeasurementUnits.Mass.Select(u => u.Type).Order());
        Assert.Equal(Enum.GetValues<LengthUnitType>().Order(), MeasurementUnits.Length.Select(u => u.Type).Order());
        Assert.Equal(MeasurementUnits.Mass.Count, MeasurementUnits.Mass.Select(u => u.Abbreviation).Distinct().Count());
        Assert.Equal(MeasurementUnits.Length.Count, MeasurementUnits.Length.Select(u => u.Abbreviation).Distinct().Count());
    }

    [Fact]
    public void StoredNumbers_AreStable()
    {
        // Rows in the database hold these numbers; they must never change.
        Assert.Equal([1, 2, 3, 4, 5, 6], MeasurementUnits.Mass.Select(u => (int)u.Type));
        Assert.Equal(["mg", "g", "kg", "t", "oz", "lb"], MeasurementUnits.Mass.Select(u => u.Abbreviation));
        Assert.Equal([1, 2, 3, 4, 5], MeasurementUnits.Length.Select(u => (int)u.Type));
        Assert.Equal(["mm", "cm", "m", "in", "ft"], MeasurementUnits.Length.Select(u => u.Abbreviation));
        Assert.Equal([1, 2, 3, 4, 5], MeasurementUnits.Volume.Select(u => (int)u.Type));
        Assert.Equal(["mm3", "cm3", "m3", "in3", "ft3"], MeasurementUnits.Volume.Select(u => u.Abbreviation));
    }

    [Theory]
    [InlineData("kg", MassUnitType.Kilogram)]
    [InlineData("KG", MassUnitType.Kilogram)]
    [InlineData(" lb ", MassUnitType.Pound)]
    public void TryParseMass_AcceptsTheAbbreviationInAnyCase(string abbreviation, MassUnitType expected)
    {
        Assert.True(MeasurementUnits.TryParseMass(abbreviation, out var unit));
        Assert.Equal(expected, unit.Type);
    }

    [Theory]
    [InlineData("3")]
    [InlineData("kilogram")]
    [InlineData("µg")]
    [InlineData("")]
    [InlineData(null)]
    public void TryParseMass_RejectsEverythingElse(string? abbreviation)
        => Assert.False(MeasurementUnits.TryParseMass(abbreviation, out _));

    [Fact]
    public void Article_KeepsTheValueAndUnitAsGiven()
    {
        var article = Article.NewArticle(new Name("Widget"));

        article.SetMetrics(Mass.FromPounds(2.5), Length.FromInches(3), null, Length.FromCentimeters(4));

        Assert.Equal(Mass.FromPounds(2.5), article.Mass);
        Assert.Equal(MassUnit.Pound, article.Mass!.Value.Unit);
        Assert.Equal(Length.FromInches(3), article.Dimension.X);
        Assert.Null(article.Dimension.Y);
        Assert.Equal(LengthUnit.Centimeter, article.Dimension.Z!.Value.Unit);

        article.SetMetrics(null, null, null, null);

        Assert.Null(article.Mass);
        Assert.Null(article.Dimension.X);
    }

    [Fact]
    public void Article_RejectsUnitsOutsideTheList_AndKeepsTheOldValues()
    {
        var article = Article.NewArticle(new Name("Widget"));
        article.SetMetrics(Mass.FromKilograms(1), Length.FromMeters(1), null, null);

        var unsupported = Assert.Throws<MassUnitNotSupportedFargoCoreException>(() => article.SetMetrics(Mass.FromMicrograms(5), null, null, null));
        Assert.Equal(FargoErrorCodes.MeasureMassUnitNotSupported, unsupported.Code);
        Assert.Equal(nameof(MassUnit.Microgram), unsupported.Unit);
        Assert.Throws<LengthUnitNotSupportedFargoCoreException>(() => article.SetMetrics(null, Length.FromKilometers(1), null, null));

        Assert.Equal(Length.FromMeters(1), article.Dimension.X);
    }

    [Fact]
    public void ContainerMaxMass_RejectsUnitsOutsideTheList()
    {
        Assert.Equal(Mass.FromTonnes(1), Article.NewArticleContainer(new Name("Silo"), Mass.FromTonnes(1)).Container!.MaxMass);

        Assert.ThrowsAny<FargoCoreException>(() => Article.NewArticleContainer(new Name("Silo"), Mass.FromStone(1)));
    }
}
