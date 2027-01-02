using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using OpenSettlers.Domain.Computer;

namespace OpenSettlers.Saves;

/// <summary>
/// What tells the rules of one content set from those of another: a checksum of every value in the rule tables. The folder of the set is no part of it,
/// and neither is the evidence of a name, which is a text for the reader of the tables.
/// </summary>
static class RulesIdentity
{
    static readonly JsonSerializerOptions Values = new()
    {
        IncludeFields = true,
        Converters =
        {
            new JsonStringEnumConverter(),
            new NameConverter<Good>(good => good.Name, Unread<Good>),
            new NameConverter<BuildingType>(type => type.Name, Unread<BuildingType>),
            new NameConverter<Job>(job => job.ToString(), Unread<Job>),
            new NameConverter<DistributionSetting>(setting => setting.Name, Unread<DistributionSetting>),
            new NameConverter<MilitarySetting>(setting => setting.Name, Unread<MilitarySetting>),
            new SortedEntriesConverter(),
        },
        TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { LeaveOutEvidence } },
    };

    /// <summary>The identity of the rules, as hexadecimal digits.</summary>
    public static string Of(RuleTables tables) =>
        Convert.ToHexString(
            SHA256.HashData(
                JsonSerializer.SerializeToUtf8Bytes(
                    new
                    {
                        // Every public table of the rules, a later one included.
                        Tables = tables,
                        // The tables that the rules give by a question alone.
                        Distribution = Enumerable.Range(0, 8).Select(tables.DistributionOrder),
                        Blows = Enumerable
                            .Range(0, FightBlows.Sequences * FightBlows.RowSize)
                            .Select(at => tables.FightBlows.Blow(0, at)),
                        Choices = Enumerable.Range(0, FightBlows.Values).Select(tables.FightBlows.Choices),
                        Poses = Enumerable
                            .Range(0, FightBlows.Values * FightBlows.RowSize)
                            .Select(at => tables.FightBlows.Pose(0, at)),
                        Characters = Enumerable
                            .Range(Character.First, Character.Last)
                            .Select(value => tables.Characters?.Of(new Character { Value = value })),
                    },
                    Values
                )
            )
        );

    static T Unread<T>(string name) => throw new NotSupportedException("The identity of the rules is only written.");

    static void LeaveOutEvidence(JsonTypeInfo info)
    {
        foreach (
            var evidence in info.Properties.Where(member => member.Name == nameof(GoodEntry.NameEvidence)).ToList()
        )
        {
            info.Properties.Remove(evidence);
        }
    }
}
