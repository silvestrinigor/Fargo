using Fargo.Core.Common;
using Fargo.Core.Events;
using Fargo.Core.Exceptions.Settings;
using Fargo.Core.Settings;

namespace Fargo.Core.Tests.Settings;

public class SettingTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static readonly Guid Actor = Guid.Parse("7a1c0000-0000-4000-8000-0000000000ac");

    private static Setting Retention(SettingKey key, double days)
        => Setting.New(key, null, TimeSpan.FromDays(days), Now, Actor);

    [Fact]
    public void New_KeepsTheValueAndWhoSetIt()
    {
        var setting = Retention(SettingKey.StockEventRetention, 30);

        Assert.Equal(SettingKey.StockEventRetention, setting.Key);
        Assert.Null(setting.Scope);
        Assert.Equal(TimeSpan.FromDays(30), setting.Value);
        Assert.Equal(Now, setting.UpdatedAt);
        Assert.Equal(Actor, setting.UpdatedByActorGuid);
    }

    [Theory]
    [InlineData(0.5)]
    [InlineData(36501)]
    public void Value_OutsideTheAllowedRange_IsRejected(double days)
    {
        var ex = Assert.Throws<SettingRetentionOutOfRangeFargoCoreException>(
            () => Retention(SettingKey.StockEventRetention, days));

        Assert.Equal(FargoErrorCodes.SettingRetentionOutOfRange, ex.Code);
        Assert.Equal(TimeSpan.FromDays(1), ex.Minimum);
        Assert.Equal(TimeSpan.FromDays(36500), ex.Maximum);
    }

    [Fact]
    public void NoSettingTakesAScope()
    {
        Assert.ThrowsAny<FargoCoreException>(
            () => Setting.New(SettingKey.AuditLogRetention, EventType.Container, TimeSpan.FromDays(30), Now, Actor));
        Assert.ThrowsAny<FargoCoreException>(
            () => Setting.New(SettingKey.StockEventRetention, EventType.Container, TimeSpan.FromDays(30), Now, Actor));
    }

    [Fact]
    public void UnknownKeyOrScope_IsRejected()
    {
        Assert.ThrowsAny<FargoCoreException>(() => Setting.ValidateScope((SettingKey)99, null));
        Assert.ThrowsAny<FargoCoreException>(() => Setting.ValidateScope(SettingKey.StockEventRetention, (EventType)99));
    }

    [Fact]
    public void EffectiveStockEventRetention_ReadsItsOwnKey()
    {
        Setting[] settings = [Retention(SettingKey.StockEventRetention, 90)];

        Assert.Equal(TimeSpan.FromDays(90), Setting.EffectiveStockEventRetention(settings));
    }

    [Fact]
    public void EffectiveStockEventRetention_IsNullWhenNothingIsSet()
    {
        Setting[] settings = [Retention(SettingKey.AuditLogRetention, 30)];

        Assert.Null(Setting.EffectiveStockEventRetention(settings));
    }

    [Fact]
    public void EffectiveAuditLogRetention_ReadsItsOwnKey()
    {
        Setting[] settings =
        [
            Retention(SettingKey.StockEventRetention, 90),
            Setting.New(SettingKey.AuditLogRetention, null, TimeSpan.FromDays(365), Now, Actor),
        ];

        Assert.Equal(TimeSpan.FromDays(365), Setting.EffectiveAuditLogRetention(settings));
    }
}
