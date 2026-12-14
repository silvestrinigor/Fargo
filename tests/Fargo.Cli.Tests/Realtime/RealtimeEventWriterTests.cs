using Fargo.Cli.Commands.Config;
using Fargo.Cli.Commands.Realtime;
using Fargo.RealtimeHub.Contracts;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Fargo.Cli.Tests.Realtime;

public class RealtimeEventWriterTests
{
    private static readonly EntityChangedNotification Notification = new(
        EntityChangedNotification.EntityTypes.Article,
        Guid.Parse("a3e9d1c2-0000-4000-8000-000000000002"),
        EntityChangedNotification.ChangeTypes.Edited,
        "article.partitions-changed",
        Guid.Parse("0a1b2c3d-0000-4000-8000-000000000003"),
        Guid.Parse("6f1c2b3a-0000-7000-8000-000000000001"),
        new DateTimeOffset(2026, 11, 6, 11, 3, 22, TimeSpan.FromHours(-3)));

    [Fact]
    public void FormatText_ShouldWriteABlockWithEveryFieldOfTheNotificationInUtc()
    {
        Assert.Equal(
            string.Join(
                Environment.NewLine,
                "2026-11-06 14:03:22Z  article.partitions-changed",
                "                      entity     article",
                "                      guid       a3e9d1c2-0000-4000-8000-000000000002",
                "                      change     edited",
                "                      by         0a1b2c3d-0000-4000-8000-000000000003"),
            RealtimeEventWriter.FormatText(Notification));
    }

    [Fact]
    public void FormatText_WithData_ShouldPutTheNameInTheHeaderAndListTheDetails()
    {
        var notification = Notification with
        {
            EventType = "item.moved",
            Data = new JsonObject
            {
                ["name"] = "Screw M6",
                ["changedFields"] = new JsonArray("name", "description"),
                ["articleGuid"] = "5b1f0e7a-0000-4000-8000-000000000010",
                ["quantity"] = 5,
                ["toItemContainerGuid"] = "8c2d4f11-0000-4000-8000-000000000011",
                ["previousBand"] = "Low",
                ["newBand"] = "High",
                ["usedMass"] = new JsonObject { ["value"] = 1.5, ["unit"] = "kg" },
            },
        };

        Assert.Equal(
            string.Join(
                Environment.NewLine,
                "2026-11-06 14:03:22Z  item.moved  Screw M6",
                "                      entity     article",
                "                      guid       a3e9d1c2-0000-4000-8000-000000000002",
                "                      change     edited",
                "                      by         0a1b2c3d-0000-4000-8000-000000000003",
                "                      changed    name, description",
                "                      article    5b1f0e7a-0000-4000-8000-000000000010",
                "                      quantity   5",
                "                      to         8c2d4f11-0000-4000-8000-000000000011",
                "                      capacity   Low -> High",
                "                      used       1.5 kg"),
            RealtimeEventWriter.FormatText(notification));
    }

    [Fact]
    public void FormatJson_ShouldWriteOneLineWithTheWireFieldNames()
    {
        var json = RealtimeEventWriter.FormatJson(Notification);

        Assert.DoesNotContain('\n', json);

        using var document = JsonDocument.Parse(json);
        Assert.Equal(
            ["entityType", "guid", "changeType", "eventType", "actorGuid", "eventId", "occurredAt", "data"],
            document.RootElement.EnumerateObject().Select(p => p.Name));
        Assert.Equal("article", document.RootElement.GetProperty("entityType").GetString());
        Assert.Equal("edited", document.RootElement.GetProperty("changeType").GetString());
        Assert.Equal("article.partitions-changed", document.RootElement.GetProperty("eventType").GetString());
    }

    [Theory]
    [InlineData("https://localhost:7571", true)]
    [InlineData("http://realtime.example/fargo", true)]
    [InlineData("ftp://realtime.example", false)]
    [InlineData("localhost:7571", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void RealtimeServerUrl_ShouldAcceptOnlyAbsoluteHttpUrls(string? value, bool expected)
    {
        Assert.Equal(expected, RealtimeServerUrl.TryParse(value, out _));
    }
}
