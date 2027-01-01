using System;
using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;

namespace OpenSettlers.Saves;

/// <summary>
/// The head in front of a save's content: the mark of the format, its version, the length of the content, and a checksum of each part. It tells a file
/// that was cut short from one whose bytes changed, and it is the same in every format version, so an engine names a version it does not read. All numbers
/// are little-endian.
/// </summary>
static class Envelope
{
    /// <summary>The format version this engine writes and reads. A change to what a save holds, or to how, takes the next number.</summary>
    public const int Version = 1;

    const int VersionAt = 8;
    const int LengthAt = VersionAt + sizeof(int);
    const int ChecksumAt = LengthAt + sizeof(long);
    const int HeadChecksumAt = ChecksumAt + SHA256.HashSizeInBytes;
    const int HeadSize = HeadChecksumAt + SHA256.HashSizeInBytes;

    static ReadOnlySpan<byte> Mark => "OSETSAVE"u8;

    /// <summary>The content with its head.</summary>
    public static byte[] Wrapped(ReadOnlySpan<byte> content, int version = Version)
    {
        var file = new byte[HeadSize + content.Length];
        Mark.CopyTo(file);
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(VersionAt), version);
        BinaryPrimitives.WriteInt64LittleEndian(file.AsSpan(LengthAt), content.Length);
        SHA256.HashData(content, file.AsSpan(ChecksumAt));
        SHA256.HashData(file.AsSpan(0, HeadChecksumAt), file.AsSpan(HeadChecksumAt));
        content.CopyTo(file.AsSpan(HeadSize));

        return file;
    }

    /// <summary>The content of a file; false with what is wrong with the file, as the end of a sentence about the save, where it gives none.</summary>
    public static bool TryUnwrap(
        byte[] file,
        [NotNullWhen(true)] out byte[]? content,
        [NotNullWhen(false)] out string? problem
    )
    {
        problem = Problem(file);
        content = problem is null ? file[HeadSize..] : null;

        return content is not null;
    }

    static string? Problem(ReadOnlySpan<byte> file)
    {
        const string Damaged = "is damaged: its bytes are not the ones that were saved";
        const string CutShort = "is cut short: the end of the file is missing";
        if (file.Length < HeadSize)
        {
            return file.StartsWith(Mark[..Math.Min(Mark.Length, file.Length)]) ? CutShort : Damaged;
        }

        if (!HasChecksum(file[..HeadChecksumAt], file[HeadChecksumAt..HeadSize]))
        {
            return Damaged;
        }

        var content = file[HeadSize..];
        if (content.Length < BinaryPrimitives.ReadInt64LittleEndian(file[LengthAt..]))
        {
            return CutShort;
        }

        if (!HasChecksum(content, file[ChecksumAt..HeadChecksumAt]))
        {
            return Damaged;
        }

        var version = BinaryPrimitives.ReadInt32LittleEndian(file[VersionAt..]);

        return version == Version ? null : $"has the format version {version}, and this engine reads version {Version}";
    }

    static bool HasChecksum(ReadOnlySpan<byte> bytes, ReadOnlySpan<byte> checksum)
    {
        Span<byte> actual = stackalloc byte[SHA256.HashSizeInBytes];
        SHA256.HashData(bytes, actual);

        return actual.SequenceEqual(checksum);
    }
}
