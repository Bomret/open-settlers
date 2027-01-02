using System;
using System.Buffers.Binary;
using System.Collections.Immutable;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using OpenSettlers.Domain.Transport;

namespace OpenSettlers.Saves;

/// <summary>
/// Writes the nodes of a map as packed bytes: the largest map has 131072 of them, and a text of their members takes several times the bytes and the time of
/// the whole other state.
/// </summary>
sealed class NodesConverter : JsonConverter<ImmutableArray<Node>>
{
    // The bytes of one node: height, owner, two terrains, object, roads, marks, deposit type and amount, and the linked slot.
    const int Size = 13;

    const int Water = 1;
    const int Lake = 2;
    const int Flag = 4;
    const int Linked = 8;

    /// <inheritdoc/>
    public override ImmutableArray<Node> Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options
    )
    {
        var bytes = reader.GetBytesFromBase64();
        if (bytes.Length % Size != 0)
        {
            throw new JsonException("The nodes are incomplete.");
        }

        var nodes = new Node[bytes.Length / Size];
        for (var at = 0; at < nodes.Length; at++)
        {
            nodes[at] = Unpacked(bytes.AsSpan(at * Size, Size));
        }

        return ImmutableCollectionsMarshal.AsImmutableArray(nodes);
    }

    /// <inheritdoc/>
    public override void Write(Utf8JsonWriter writer, ImmutableArray<Node> value, JsonSerializerOptions options)
    {
        var bytes = new byte[value.Length * Size];
        for (var at = 0; at < value.Length; at++)
        {
            Pack(value[at], bytes.AsSpan(at * Size, Size));
        }

        writer.WriteBase64StringValue(bytes);
    }

    static void Pack(Node node, Span<byte> to)
    {
        to[0] = checked((byte)node.Height);
        to[1] = checked((byte)node.Owner.Code);
        to[2] = checked((byte)node.Upper.Code);
        to[3] = checked((byte)node.Lower.Code);
        to[4] = node.Object.Code;
        to[5] = node.Roads.Bits;
        to[6] = (byte)(
            (node.WaterTriangle ? Water : 0)
            | (node.LakeMark ? Lake : 0)
            | (node.FlagMark ? Flag : 0)
            | (node.Link is null ? 0 : Linked)
        );
        to[7] = checked((byte)node.DepositType);
        to[8] = checked((byte)node.DepositAmount);
        BinaryPrimitives.WriteInt32LittleEndian(to[9..], node.LinkedSlot);
    }

    static Node Unpacked(ReadOnlySpan<byte> from)
    {
        var node = new Node
        {
            Height = from[0],
            Owner = new Owner { Code = from[1] },
            Upper = new Terrain { Code = from[2] },
            Lower = new Terrain { Code = from[3] },
            Object = new MapObject { Code = from[4] },
            Roads = new RoadSet { Bits = from[5] },
            WaterTriangle = (from[6] & Water) != 0,
            LakeMark = (from[6] & Lake) != 0,
            FlagMark = (from[6] & Flag) != 0,
        };
        // A new link clears the deposit, so the deposit follows it.
        if ((from[6] & Linked) != 0)
        {
            node.LinkTo(BinaryPrimitives.ReadInt32LittleEndian(from[9..]));
        }

        node.DepositType = from[7];
        node.DepositAmount = from[8];

        return node;
    }
}
